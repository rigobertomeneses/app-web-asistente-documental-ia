using Asistente.Api.Contracts;
using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Asistente.Api.Usage;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.UseCases;

/// <summary>
/// Stores the usage of one answer and prices it with <see cref="PriceTable"/> (ADR 0005). One row per message:
/// recording the same message again returns the stored cost and writes nothing.
/// </summary>
public sealed partial class RecordUsage(AppDbContext db, PriceTable prices, TimeProvider clock, ILogger<RecordUsage> logger) : IUsageRecorder
{
    public async Task<decimal> RecordAsync(UsageEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        var existing = await StoredCostAsync(entry.MessageId, cancellationToken).ConfigureAwait(false);
        if (existing is { } stored)
        {
            return stored;
        }

        var priced = prices.Cost(entry.Provider, entry.Model, entry.Tokens);
        if (priced is null)
        {
            LogUnknownModel(logger, entry.Model, entry.Provider, PriceTable.SectionName);
        }
        var cost = priced ?? 0m;

        var record = new UsageRecord
        {
            MessageId = entry.MessageId,
            UserId = entry.UserId,
            Provider = entry.Provider,
            Model = entry.Model,
            InputTokens = entry.Tokens.InputTokens,
            OutputTokens = entry.Tokens.OutputTokens,
            CacheReadTokens = entry.Tokens.CacheReadTokens,
            CacheWriteTokens = entry.Tokens.CacheWriteTokens,
            CostUsd = cost,
            LatencyMs = Math.Max(0, entry.LatencyMs),
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        db.UsageRecords.Add(record);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (DbUpdateException)
        {
            // Another call stored this message first (unique message_id): keep its row.
            db.Entry(record).State = EntityState.Detached;
            if (await StoredCostAsync(entry.MessageId, cancellationToken).ConfigureAwait(false) is { } raced)
            {
                return raced;
            }
            throw;
        }
        return cost;
    }

    private async Task<decimal?> StoredCostAsync(int messageId, CancellationToken cancellationToken) =>
        await db.UsageRecords.AsNoTracking()
            .Where(u => u.MessageId == messageId)
            .Select(u => (decimal?)u.CostUsd)
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);

    [LoggerMessage(Level = LogLevel.Warning, Message = "No price for model {Model} (provider {Provider}): cost recorded as 0. Add it under {Section}.")]
    private static partial void LogUnknownModel(ILogger logger, string model, string provider, string section);
}
