using System.Text;
using Asistente.Api.Ai;
using Asistente.Api.Contracts;
using Asistente.Api.Conversations;

namespace Asistente.Api.UseCases;

/// <summary>How an answer ended. <see cref="ModelFailed"/> means the stream must end with <c>model_unavailable</c>.</summary>
public sealed record AnswerOutcome(string Text, string StopReason, TokenUsage Tokens, string Model, string Provider, bool ModelFailed);

/// <summary>Stores a validated citation and returns it as the panel will see it (with its stored id).</summary>
public delegate Task<CitationDto> CitationStore(AnswerCitation citation, RetrievedChunk source);

/// <summary>
/// The part of <see cref="AskQuestion"/> that needs no database: the «no sé» rule, the model stream, the citation
/// check and the stop reason. Kept apart so the rules are testable with a stub model and a collecting sink.
/// </summary>
public sealed partial class AskQuestionAnswerer(IAnswerModel model, ICitationValidator citationValidator, ILogger<AskQuestionAnswerer> logger)
{
    public const string NoSourcesEs = "No sé: no encontré nada sobre esto en los documentos cargados.";
    public const string NoSourcesEn = "I don't know: I found nothing about this in the loaded documents.";

    private static readonly TokenUsage NoTokens = new(0, 0, 0, 0);

    public static string NoSourcesText(string language) =>
        language.StartsWith("en", StringComparison.OrdinalIgnoreCase) ? NoSourcesEn : NoSourcesEs;

    public async Task<AnswerOutcome> AnswerAsync(
        AnswerRequest request, int messageId, AnswerEmitter emitter, CitationStore storeCitation, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(emitter);
        ArgumentNullException.ThrowIfNull(storeCitation);

        if (emitter.Cancelled)
        {
            return new AnswerOutcome("", "cancelled", NoTokens, model.Model, model.Provider, false);
        }

        if (request.Sources.Count == 0)
        {
            // «No sé» by threshold: deterministic, free, the model is not called (ADR 0006).
            var noSources = NoSourcesText(request.Language);
            await emitter.SendAsync(AnswerStreamEvents.Delta, new DeltaEventData(noSources)).ConfigureAwait(false);
            return new AnswerOutcome(noSources, "no_sources", NoTokens, model.Model, model.Provider, false);
        }

        var text = new StringBuilder();
        AnswerCompleted? completed = null;
        try
        {
            await foreach (var answerEvent in model.StreamAsync(request, ct).ConfigureAwait(false))
            {
                switch (answerEvent)
                {
                    case AnswerDelta delta:
                        text.Append(delta.Text);
                        await emitter.SendAsync(AnswerStreamEvents.Delta, new DeltaEventData(delta.Text)).ConfigureAwait(false);
                        break;
                    case AnswerCitation citation:
                        var check = citationValidator.Validate(citation, request.Sources);
                        if (!check.IsValid)
                        {
                            LogCitationDropped(logger, messageId, citation.ChunkId, check.Reason ?? "invalid");
                            break;
                        }
                        var source = request.Sources.First(s => s.ChunkId == citation.ChunkId);
                        var stored = await storeCitation(citation, source).ConfigureAwait(false);
                        await emitter.SendAsync(AnswerStreamEvents.Citation, stored).ConfigureAwait(false);
                        break;
                    case AnswerCompleted done:
                        completed = done;
                        break;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            emitter.Cancelled = true;
        }
        catch (ModelUnavailableException)
        {
            return new AnswerOutcome("", "error", NoTokens, model.Model, model.Provider, true);
        }

        var stopReason = emitter.Cancelled || ct.IsCancellationRequested ? "cancelled" : completed?.StopReason ?? "completed";
        // A refusal is shown as «No puedo responder esto» with no citations; any partial text is discarded.
        var finalText = stopReason == "refused" ? "" : text.ToString();
        return new AnswerOutcome(
            finalText,
            stopReason,
            completed?.Usage ?? NoTokens,
            completed?.Model ?? model.Model,
            completed?.Provider ?? model.Provider,
            false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Citation dropped on message {MessageId}: chunk {ChunkId}, reason {Reason}")]
    private static partial void LogCitationDropped(ILogger logger, int messageId, int chunkId, string reason);
}

/// <summary>Writes events while the client is connected; after a disconnect it only remembers that it was cancelled.</summary>
public sealed class AnswerEmitter(IAnswerStreamSink sink, CancellationToken ct)
{
    public bool Cancelled { get; set; }

    public async Task SendAsync(string eventName, object data)
    {
        if (Cancelled || ct.IsCancellationRequested)
        {
            Cancelled = true;
            return;
        }
        try
        {
            await sink.SendAsync(eventName, data, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Cancelled = true;
        }
        catch (IOException)
        {
            Cancelled = true;
        }
    }

    public async Task SendErrorAsync(string code)
    {
        if (Cancelled || ct.IsCancellationRequested)
        {
            return;
        }
        try
        {
            await sink.SendErrorAsync(code, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Cancelled = true;
        }
        catch (IOException)
        {
            Cancelled = true;
        }
    }
}
