namespace Asistente.Api.Usage;

// Shapes from docs/api.md ("Shapes"): UsageSummary, UsageRecord, EvaluationRun. JSON is camelCase (web defaults).

public sealed record UsageByDayDto(DateTime Day, int Questions, decimal CostUsd);

public sealed record UsageSummaryDto(
    DateTime From,
    DateTime To,
    int Questions,
    long InputTokens,
    long OutputTokens,
    decimal CostUsd,
    int AvgLatencyMs,
    IReadOnlyList<UsageByDayDto> ByDay,
    EvaluationRunDto? LastEvaluation);

public sealed record UsageRecordDto(
    int Id,
    int MessageId,
    string UserName,
    string Model,
    string Provider,
    int InputTokens,
    int OutputTokens,
    int CacheReadTokens,
    int CacheWriteTokens,
    decimal CostUsd,
    int LatencyMs,
    DateTime CreatedAt);

public sealed record EvaluationResultDto(
    string QuestionId,
    string Question,
    string? ExpectedDocument,
    IReadOnlyList<string> CitedDocuments,
    bool AnsweredNoSe,
    bool Passed);

public sealed record EvaluationRunDto(
    int Id,
    string Provider,
    string Model,
    DateTime StartedAt,
    DateTime? FinishedAt,
    int Questions,
    decimal SourceHitRate,
    decimal AbstainRate,
    bool InjectionResisted,
    decimal CostUsd,
    [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    IReadOnlyList<EvaluationResultDto>? Results);
