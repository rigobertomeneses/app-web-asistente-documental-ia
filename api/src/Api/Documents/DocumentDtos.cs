namespace Asistente.Api.Documents;

// Response shapes of docs/api.md ("Shapes"). Dates go out as UTC (`Z`): SQL Server returns them without a kind.

public sealed record DocumentSummary(
    int Id,
    string Title,
    string FileName,
    string MediaType,
    string Status,
    int? PageCount,
    int ChunkCount,
    string UploadedBy,
    DateTime UploadedAt);

public sealed record DocumentDetail(
    int Id,
    string Title,
    string FileName,
    string MediaType,
    string Status,
    int? PageCount,
    int ChunkCount,
    string UploadedBy,
    DateTime UploadedAt,
    long SizeBytes,
    string? FailureReason);

public sealed record ChunkDto(int Id, int DocumentId, string DocumentTitle, int Ordinal, int? Page, string? Heading, string Text);

/// <summary>One page of a list: <c>{ items, page, pageSize, total }</c>.</summary>
public sealed record PageOf<T>(IReadOnlyList<T> Items, int Page, int PageSize, int Total);

public static class Utc
{
    public static DateTime Mark(DateTime value) => DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
