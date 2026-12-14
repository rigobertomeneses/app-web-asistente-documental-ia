using System.Text.Json.Serialization;
using Asistente.Api.Data.Entities;

namespace Asistente.Api.Conversations;

// Shapes from docs/api.md ("Shapes"). JSON is camelCase (web defaults).

public sealed record CreateConversationRequest(string? Title);

public sealed record AskRequest(string? Question);

public sealed record PageDto<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public sealed record ConversationDto(
    int Id,
    string Title,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyList<MessageDto>? Messages);

public sealed record MessageDto(
    int Id,
    string Role,
    string Text,
    string? StopReason,
    DateTime CreatedAt,
    IReadOnlyList<CitationDto> Citations,
    UsageDto? Usage);

public sealed record CitationDto(
    int Id,
    int? ChunkId,
    int DocumentId,
    string DocumentTitle,
    int? Page,
    string QuotedText,
    int? StartIndex,
    int? EndIndex);

public sealed record UsageDto(
    int InputTokens,
    int OutputTokens,
    int CacheReadTokens,
    int CacheWriteTokens,
    decimal CostUsd,
    int LatencyMs,
    string Model,
    string Provider);

public static class ConversationMapping
{
    /// <summary>SQL Server returns unspecified kinds; every stored date is UTC, so it is marked before serializing.</summary>
    public static DateTime Utc(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);

    public static ConversationDto ToDto(Conversation c, string fallbackTitle, IReadOnlyList<MessageDto>? messages = null) =>
        new(c.Id, string.IsNullOrWhiteSpace(c.Title) ? fallbackTitle : c.Title, Utc(c.CreatedAt), Utc(c.UpdatedAt), messages);

    public static MessageDto ToDto(Message m) => new(
        m.Id,
        m.Role,
        m.Text,
        m.StopReason,
        Utc(m.CreatedAt),
        m.Citations.OrderBy(x => x.Id).Select(ToDto).ToList(),
        m.Usage is null ? null : ToDto(m.Usage));

    public static CitationDto ToDto(Citation c) =>
        new(c.Id, c.ChunkId, c.DocumentId, c.DocumentTitle, c.Page, c.QuotedText, c.StartIndex, c.EndIndex);

    public static UsageDto ToDto(UsageRecord u) => new(
        u.InputTokens, u.OutputTokens, u.CacheReadTokens, u.CacheWriteTokens, u.CostUsd, u.LatencyMs, u.Model, u.Provider);
}
