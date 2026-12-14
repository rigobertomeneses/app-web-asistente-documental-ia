namespace Asistente.Api.Data.Entities;

public static class Roles
{
    public const string Owner = "owner";
    public const string Staff = "staff";
}

public static class DocumentStatus
{
    public const string Processing = "processing";
    public const string Ready = "ready";
    public const string Failed = "failed";
}

public sealed class User
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string Email { get; set; }
    public string PasswordHash { get; set; } = "";
    public required string Role { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class Document
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string FileName { get; set; }
    public required string MediaType { get; set; }
    public long SizeBytes { get; set; }
    public required string Sha256 { get; set; }
    public string Status { get; set; } = DocumentStatus.Processing;
    public string? FailureReason { get; set; }
    public int? PageCount { get; set; }
    public int ChunkCount { get; set; }
    public int TokenCount { get; set; }
    public int UploadedById { get; set; }
    public User? UploadedBy { get; set; }
    public DateTime UploadedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public List<Chunk> Chunks { get; set; } = [];
}

public sealed class Chunk
{
    public int Id { get; set; }
    public int DocumentId { get; set; }
    public Document? Document { get; set; }
    public int Ordinal { get; set; }
    public int? Page { get; set; }
    public string? Heading { get; set; }
    public required string Text { get; set; }
    public int Length { get; set; }
}

public sealed class Term
{
    public int Id { get; set; }
    public required string Value { get; set; }
    public int DocumentFrequency { get; set; }
}

public sealed class ChunkTerm
{
    public int TermId { get; set; }
    public Term? Term { get; set; }
    public int ChunkId { get; set; }
    public Chunk? Chunk { get; set; }
    public short Frequency { get; set; }
}

public sealed class Conversation
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public required string Title { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<Message> Messages { get; set; } = [];
}

public sealed class Message
{
    public int Id { get; set; }
    public int ConversationId { get; set; }
    public Conversation? Conversation { get; set; }
    public required string Role { get; set; }
    public string Text { get; set; } = "";
    public string? StopReason { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<Citation> Citations { get; set; } = [];
    public UsageRecord? Usage { get; set; }
}

public sealed class Citation
{
    public int Id { get; set; }
    public int MessageId { get; set; }
    public Message? Message { get; set; }
    public int? ChunkId { get; set; }
    public Chunk? Chunk { get; set; }
    public int DocumentId { get; set; }
    public required string DocumentTitle { get; set; }
    public int? Page { get; set; }
    public required string QuotedText { get; set; }
    public int? StartIndex { get; set; }
    public int? EndIndex { get; set; }
}

public sealed class UsageRecord
{
    public int Id { get; set; }
    public int MessageId { get; set; }
    public Message? Message { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public required string Provider { get; set; }
    public required string Model { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int CacheReadTokens { get; set; }
    public int CacheWriteTokens { get; set; }
    public decimal CostUsd { get; set; }
    public int LatencyMs { get; set; }
    public DateTime CreatedAt { get; set; }
}

public sealed class EvaluationRun
{
    public int Id { get; set; }
    public required string Provider { get; set; }
    public required string Model { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public int Questions { get; set; }
    public decimal SourceHitRate { get; set; }
    public decimal AbstainRate { get; set; }
    public bool InjectionResisted { get; set; }
    public decimal CostUsd { get; set; }
    public List<EvaluationResult> Results { get; set; } = [];
}

public sealed class EvaluationResult
{
    public int Id { get; set; }
    public int RunId { get; set; }
    public EvaluationRun? Run { get; set; }
    public required string QuestionId { get; set; }
    public required string Question { get; set; }
    public string? ExpectedDocument { get; set; }
    public string CitedDocuments { get; set; } = "";
    public bool AnsweredNoSe { get; set; }
    public bool Passed { get; set; }
}
