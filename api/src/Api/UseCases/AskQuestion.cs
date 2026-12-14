using System.Diagnostics;
using Asistente.Api.Ai;
using Asistente.Api.Ai.Prompt;
using Asistente.Api.Contracts;
using Asistente.Api.Conversations;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.UseCases;

public enum AskRejection
{
    None,
    NotFound,
    Forbidden,
    Invalid,
    NoReadyDocuments,
}

/// <summary>The checks done before the stream opens; anything but <see cref="AskRejection.None"/> is a plain JSON error.</summary>
public sealed record AskPreparation(AskRejection Rejection, Conversation? Conversation, string Question, string? ValidationError)
{
    public static AskPreparation Rejected(AskRejection rejection, string? validationError = null) =>
        new(rejection, null, "", validationError);
}

/// <summary>
/// Answers one question in a conversation (flows.md §3): stores the question, searches, streams the answer with
/// validated citations (<see cref="AskQuestionAnswerer"/>), records usage and stores the answer. Closing the
/// connection stores the partial answer as <c>cancelled</c>.
/// </summary>
public sealed class AskQuestion(
    AppDbContext db,
    ConversationService conversations,
    IRetriever retriever,
    IInjectionDetector injectionDetector,
    AskQuestionAnswerer answerer,
    IUsageRecorder usageRecorder,
    IConfiguration configuration,
    AiOptions options,
    TimeProvider clock)
{
    public const int MaxQuestionLength = 1000;
    public const int MaxQuotedLength = 2000;
    public const string QuestionRequired = "question_required";
    public const string QuestionTooLong = "question_too_long";

    /// <summary>Returns null when the question is valid, or the error key (1 to 1 000 characters after trimming).</summary>
    public static string? ValidateQuestion(string? question)
    {
        var trimmed = question?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return QuestionRequired;
        }
        return trimmed.Length > MaxQuestionLength ? QuestionTooLong : null;
    }

    /// <summary>404, 403, 422 and 409 checks, in that order, before anything is stored or streamed.</summary>
    public async Task<AskPreparation> PrepareAsync(int userId, int conversationId, string? question, CancellationToken ct)
    {
        var (access, conversation) = await conversations
            .FindAsync(userId, conversationId, withMessages: false, ct)
            .ConfigureAwait(false);
        if (access == ConversationAccess.NotFound)
        {
            return AskPreparation.Rejected(AskRejection.NotFound);
        }
        if (access == ConversationAccess.Forbidden)
        {
            return AskPreparation.Rejected(AskRejection.Forbidden);
        }
        var error = ValidateQuestion(question);
        if (error is not null)
        {
            return AskPreparation.Rejected(AskRejection.Invalid, error);
        }
        var anyReady = await db.Documents.AnyAsync(d => d.Status == DocumentStatus.Ready, ct).ConfigureAwait(false);
        if (!anyReady)
        {
            return AskPreparation.Rejected(AskRejection.NoReadyDocuments);
        }
        return new AskPreparation(AskRejection.None, conversation, question!.Trim(), null);
    }

    /// <summary>
    /// Streams the answer to <paramref name="sink"/> and returns its stop reason (or <c>error</c>).
    /// <paramref name="ct"/> is the client connection: when it is cancelled the model call stops and what was written
    /// is stored with <c>cancelled</c>. Storage always uses <see cref="CancellationToken.None"/>.
    /// </summary>
    public async Task<string> StreamAsync(
        AskPreparation preparation, int userId, string language, IAnswerStreamSink sink, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(preparation);
        ArgumentNullException.ThrowIfNull(sink);
        var conversation = preparation.Conversation
            ?? throw new InvalidOperationException("StreamAsync needs an accepted preparation.");
        var question = preparation.Question;
        var history = await LoadHistoryAsync(conversation.Id, ct).ConfigureAwait(false);

        // 1. Store the question and the (empty) answer first, so the question survives any failure.
        var now = clock.GetUtcNow().UtcDateTime;
        var userMessage = new Message { ConversationId = conversation.Id, Role = "user", Text = question, CreatedAt = now };
        var answer = new Message { ConversationId = conversation.Id, Role = "assistant", Text = "", CreatedAt = now.AddTicks(1) };
        if (string.IsNullOrWhiteSpace(conversation.Title))
        {
            conversation.Title = ConversationService.TitleFromQuestion(question);
        }
        conversation.UpdatedAt = now;
        db.Messages.AddRange(userMessage, answer);
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        var emitter = new AnswerEmitter(sink, ct);
        await emitter.SendAsync(AnswerStreamEvents.Start, new StartEventData(answer.Id, userMessage.Id)).ConfigureAwait(false);

        // 2. Search.
        var stopwatch = Stopwatch.StartNew();
        IReadOnlyList<RetrievedChunk> sources = [];
        try
        {
            sources = await retriever.SearchAsync(question, configuration.GetValue("Search:TopK", 6), ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            emitter.Cancelled = true;
        }
        // A source that reads like an order to the assistant is still sent as data; the flag lets the panel say so.
        var flagged = injectionDetector.ScanSources(sources).Select(r => r.ChunkId).ToHashSet();
        await emitter.SendAsync(AnswerStreamEvents.Sources, new SourcesEventData(sources
            .Select(s => new SourceDto(s.ChunkId, s.DocumentId, s.DocumentTitle, s.Page, s.Score, flagged.Contains(s.ChunkId)))
            .ToList())).ConfigureAwait(false);

        // 3. Answer: «no sé» without the model, or the model stream with validated citations.
        var request = new AnswerRequest(question, sources, history, language);
        var outcome = await answerer
            .AnswerAsync(request, answer.Id, emitter, (citation, source) => StoreCitationAsync(answer.Id, citation, source), ct)
            .ConfigureAwait(false);

        if (outcome.ModelFailed)
        {
            // The question stays stored without an answer (flows.md §3, "Model failure").
            db.Citations.RemoveRange(db.Citations.Local.Where(c => c.MessageId == answer.Id).ToList());
            db.Messages.Remove(answer);
            await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
            await emitter.SendErrorAsync("model_unavailable").ConfigureAwait(false);
            return "error";
        }
        if (outcome.StopReason == "refused")
        {
            db.Citations.RemoveRange(db.Citations.Local.Where(c => c.MessageId == answer.Id).ToList());
        }

        // 4. Store the answer and its usage.
        stopwatch.Stop();
        answer.Text = outcome.Text;
        answer.StopReason = outcome.StopReason;
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);

        var latencyMs = (int)stopwatch.ElapsedMilliseconds;
        var tokens = outcome.Tokens;
        var cost = await usageRecorder
            .RecordAsync(new UsageEntry(answer.Id, userId, outcome.Provider, outcome.Model, tokens, latencyMs), CancellationToken.None)
            .ConfigureAwait(false);

        await emitter.SendAsync(AnswerStreamEvents.Usage, new UsageEventData(
            tokens.InputTokens, tokens.OutputTokens, tokens.CacheReadTokens, tokens.CacheWriteTokens,
            cost, latencyMs, outcome.Model, outcome.Provider)).ConfigureAwait(false);
        await emitter.SendAsync(AnswerStreamEvents.Done, new DoneEventData(answer.Id, outcome.StopReason)).ConfigureAwait(false);
        return outcome.StopReason;
    }

    /// <summary>Copies document id, title, page and quoted text, so the citation survives a deleted document.</summary>
    private async Task<CitationDto> StoreCitationAsync(int messageId, AnswerCitation citation, RetrievedChunk source)
    {
        var quoted = citation.QuotedText.Trim();
        var entity = new Citation
        {
            MessageId = messageId,
            ChunkId = source.ChunkId,
            DocumentId = source.DocumentId,
            DocumentTitle = source.DocumentTitle,
            Page = source.Page,
            QuotedText = quoted.Length > MaxQuotedLength ? quoted[..MaxQuotedLength] : quoted,
            StartIndex = citation.StartIndex,
            EndIndex = citation.EndIndex,
        };
        db.Citations.Add(entity);
        // Saved now so the event carries the stored id the panel will see again in the history.
        await db.SaveChangesAsync(CancellationToken.None).ConfigureAwait(false);
        return ConversationMapping.ToDto(entity);
    }

    /// <summary>The last question/answer pairs with a non-empty answer, oldest first, so roles alternate.</summary>
    private async Task<IReadOnlyList<ConversationTurn>> LoadHistoryAsync(int conversationId, CancellationToken ct)
    {
        if (options.HistoryTurns <= 0)
        {
            return [];
        }
        var messages = await db.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            .Select(m => new { m.Role, m.Text, m.StopReason })
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var pairs = new List<(string Question, string Answer)>();
        for (var i = 0; i + 1 < messages.Count; i++)
        {
            var (q, a) = (messages[i], messages[i + 1]);
            if (q.Role == "user" && a.Role == "assistant" && !string.IsNullOrWhiteSpace(a.Text) && a.StopReason != "refused")
            {
                pairs.Add((q.Text, a.Text));
                i++;
            }
        }
        return pairs
            .TakeLast(options.HistoryTurns)
            .SelectMany(p => new[] { new ConversationTurn("user", p.Question), new ConversationTurn("assistant", p.Answer) })
            .ToList();
    }
}
