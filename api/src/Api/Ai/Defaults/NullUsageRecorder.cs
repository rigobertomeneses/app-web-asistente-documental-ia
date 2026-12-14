using Asistente.Api.Contracts;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;

namespace Asistente.Api.Ai.Defaults;

/// <summary>
/// Default recorder until <c>AddUsage</c> registers the priced one: it stores the usage row with cost 0 so the
/// conversation history shows tokens and latency. <c>AddUsage</c> runs after <c>AddAnswerModel</c> and wins.
/// </summary>
public sealed class NullUsageRecorder(AppDbContext db, TimeProvider clock) : IUsageRecorder
{
    public async Task<decimal> RecordAsync(UsageEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        db.UsageRecords.Add(new UsageRecord
        {
            MessageId = entry.MessageId,
            UserId = entry.UserId,
            Provider = entry.Provider,
            Model = entry.Model,
            InputTokens = entry.Tokens.InputTokens,
            OutputTokens = entry.Tokens.OutputTokens,
            CacheReadTokens = entry.Tokens.CacheReadTokens,
            CacheWriteTokens = entry.Tokens.CacheWriteTokens,
            CostUsd = 0m,
            LatencyMs = entry.LatencyMs,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        });
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return 0m;
    }
}
