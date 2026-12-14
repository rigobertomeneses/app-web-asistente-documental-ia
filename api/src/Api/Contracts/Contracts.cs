namespace Asistente.Api.Contracts;

// Shared server interfaces (docs/api.md, "Shared server interfaces"). F3 declares them; each task implements its own.
// Changing a shape here is a contract change: only the orchestrator does it.

/// <summary>A fragment found by the search, with its relevance score for this query only.</summary>
public sealed record RetrievedChunk(
    int ChunkId,
    int DocumentId,
    string DocumentTitle,
    int? Page,
    string? Heading,
    string Text,
    double Score);

public interface IRetriever
{
    /// <summary>Top <paramref name="topK"/> chunks above the relevance threshold; empty when nothing is relevant.</summary>
    Task<IReadOnlyList<RetrievedChunk>> SearchAsync(string question, int topK, CancellationToken cancellationToken);
}

public sealed record ConversationTurn(string Role, string Text);

public sealed record AnswerRequest(
    string Question,
    IReadOnlyList<RetrievedChunk> Sources,
    IReadOnlyList<ConversationTurn> History,
    string Language);

public sealed record TokenUsage(int InputTokens, int OutputTokens, int CacheReadTokens, int CacheWriteTokens);

/// <summary>What an answer model streams back. Exactly one <see cref="AnswerCompleted"/> ends the stream.</summary>
public abstract record AnswerEvent;

public sealed record AnswerDelta(string Text) : AnswerEvent;

/// <summary>A citation the model produced, pointing to one of the sources by chunk id.</summary>
public sealed record AnswerCitation(int ChunkId, string QuotedText, int? StartIndex, int? EndIndex) : AnswerEvent;

/// <summary>StopReason: completed, refused or cancelled (no_sources is decided before calling the model).</summary>
public sealed record AnswerCompleted(string StopReason, TokenUsage Usage, string Model, string Provider) : AnswerEvent;

public interface IAnswerModel
{
    string Provider { get; }

    string Model { get; }

    IAsyncEnumerable<AnswerEvent> StreamAsync(AnswerRequest request, CancellationToken cancellationToken);
}

public sealed record UsageEntry(int MessageId, int UserId, string Provider, string Model, TokenUsage Tokens, int LatencyMs);

public interface IUsageRecorder
{
    /// <summary>Stores the usage of one answer and returns its cost in US dollars.</summary>
    Task<decimal> RecordAsync(UsageEntry entry, CancellationToken cancellationToken);
}

public sealed record CitationCheck(bool IsValid, string? Reason);

public interface ICitationValidator
{
    /// <summary>A citation is valid only if it points to a chunk that was sent as a source and quotes its text.</summary>
    CitationCheck Validate(AnswerCitation citation, IReadOnlyList<RetrievedChunk> sources);
}
