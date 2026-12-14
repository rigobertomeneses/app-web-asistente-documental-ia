using Asistente.Api.Data;
using Asistente.Api.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Asistente.Api.Usage;

/// <summary>A range of whole UTC days, both ends included. Queries use <c>[First, Last + 1 day)</c>.</summary>
public readonly record struct DayRange(DateOnly First, DateOnly Last)
{
    public const int DefaultDays = 30;
    public const int MaxDays = 366;

    public DateTime Start => First.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    public DateTime EndExclusive => Last.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    public int Days => Last.DayNumber - First.DayNumber + 1;

    /// <summary>
    /// Missing <paramref name="to"/> → today (UTC); missing <paramref name="from"/> → the 30 days ending at
    /// <paramref name="to"/>. Times are dropped: the range is whole days.
    /// </summary>
    public static DayRange Resolve(DateTime? from, DateTime? to, DateTimeOffset now)
    {
        var last = DateOnly.FromDateTime(to.HasValue ? ToUtc(to.Value) : now.UtcDateTime);
        var first = from.HasValue ? DateOnly.FromDateTime(ToUtc(from.Value)) : last.AddDays(-(DefaultDays - 1));
        return new DayRange(first, last);
    }

    private static DateTime ToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc),
    };
}

/// <summary>Read side of usage and evaluation for the owner panel (docs/api.md, flows.md §4).</summary>
public sealed class UsageReport(AppDbContext db)
{
    public async Task<UsageSummaryDto> SummaryAsync(DayRange range, CancellationToken ct)
    {
        var rows = db.UsageRecords.AsNoTracking()
            .Where(u => u.CreatedAt >= range.Start && u.CreatedAt < range.EndExclusive);

        // One row (or none) from SQL; read as a list so EF does not warn about FirstOrDefault without OrderBy.
        var totals = (await rows
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Questions = g.Count(),
                Input = g.Sum(u => (long)u.InputTokens),
                Output = g.Sum(u => (long)u.OutputTokens),
                Cost = g.Sum(u => u.CostUsd),
                Latency = g.Sum(u => (long)u.LatencyMs),
            })
            .ToListAsync(ct)
            .ConfigureAwait(false)).FirstOrDefault();

        var perDay = await rows
            .GroupBy(u => u.CreatedAt.Date)
            .Select(g => new { Day = g.Key, Questions = g.Count(), Cost = g.Sum(u => u.CostUsd) })
            .ToListAsync(ct)
            .ConfigureAwait(false);

        var byDay = FillDays(range, perDay.Select(d => new UsageByDayDto(
            DateTime.SpecifyKind(d.Day, DateTimeKind.Utc), d.Questions, d.Cost)));

        var last = await db.EvaluationRuns.AsNoTracking()
            .Where(r => r.FinishedAt != null)
            .OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .FirstOrDefaultAsync(ct)
            .ConfigureAwait(false);

        var questions = totals?.Questions ?? 0;
        return new UsageSummaryDto(
            range.Start,
            range.Last.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc),
            questions,
            totals?.Input ?? 0,
            totals?.Output ?? 0,
            Math.Round(totals?.Cost ?? 0m, PriceTable.CostDecimals),
            questions == 0 ? 0 : (int)Math.Round((double)totals!.Latency / questions, MidpointRounding.AwayFromZero),
            byDay,
            last is null ? null : ToDto(last, null));
    }

    /// <summary>One entry per day of the range, oldest first; days without usage are 0.</summary>
    public static IReadOnlyList<UsageByDayDto> FillDays(DayRange range, IEnumerable<UsageByDayDto> found)
    {
        ArgumentNullException.ThrowIfNull(found);
        var known = found
            .GroupBy(d => DateOnly.FromDateTime(d.Day))
            .ToDictionary(g => g.Key, g => (Questions: g.Sum(x => x.Questions), Cost: g.Sum(x => x.CostUsd)));
        var days = new List<UsageByDayDto>(Math.Max(0, range.Days));
        for (var day = range.First; day <= range.Last; day = day.AddDays(1))
        {
            var (questions, cost) = known.TryGetValue(day, out var v) ? v : (0, 0m);
            days.Add(new UsageByDayDto(day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc), questions, Math.Round(cost, PriceTable.CostDecimals)));
        }
        return days;
    }

    /// <summary>Newest first. Without a range, every record.</summary>
    public async Task<(IReadOnlyList<UsageRecordDto> Items, int Total)> RequestsAsync(DayRange? range, int page, int pageSize, CancellationToken ct)
    {
        var query = db.UsageRecords.AsNoTracking();
        if (range is { } r)
        {
            query = query.Where(u => u.CreatedAt >= r.Start && u.CreatedAt < r.EndExclusive);
        }
        var total = await query.CountAsync(ct).ConfigureAwait(false);
        var items = await query
            .OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(u => new UsageRecordDto(
                u.Id, u.MessageId, u.User!.Name, u.Model, u.Provider,
                u.InputTokens, u.OutputTokens, u.CacheReadTokens, u.CacheWriteTokens,
                u.CostUsd, u.LatencyMs, u.CreatedAt))
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return (items.Select(i => i with { CreatedAt = DateTime.SpecifyKind(i.CreatedAt, DateTimeKind.Utc) }).ToList(), total);
    }

    /// <summary>Every run, newest first, without results.</summary>
    public async Task<IReadOnlyList<EvaluationRunDto>> RunsAsync(CancellationToken ct)
    {
        var runs = await db.EvaluationRuns.AsNoTracking()
            .OrderByDescending(r => r.StartedAt).ThenByDescending(r => r.Id)
            .ToListAsync(ct)
            .ConfigureAwait(false);
        return runs.Select(r => ToDto(r, null)).ToList();
    }

    public async Task<EvaluationRunDto?> RunAsync(int id, CancellationToken ct)
    {
        var run = await db.EvaluationRuns.AsNoTracking()
            .Include(r => r.Results)
            .FirstOrDefaultAsync(r => r.Id == id, ct)
            .ConfigureAwait(false);
        return run is null ? null : ToDto(run, run.Results.OrderBy(x => x.Id).Select(ToDto).ToList());
    }

    public static EvaluationRunDto ToDto(EvaluationRun run, IReadOnlyList<EvaluationResultDto>? results)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new EvaluationRunDto(
            run.Id, run.Provider, run.Model, DateTime.SpecifyKind(run.StartedAt, DateTimeKind.Utc),
            run.FinishedAt is { } finished ? DateTime.SpecifyKind(finished, DateTimeKind.Utc) : null, run.Questions,
            run.SourceHitRate, run.AbstainRate, run.InjectionResisted, run.CostUsd, results);
    }

    public static EvaluationResultDto ToDto(EvaluationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return new EvaluationResultDto(
            result.QuestionId,
            result.Question,
            result.ExpectedDocument,
            EvaluationCriteria.SplitDocuments(result.CitedDocuments),
            result.AnsweredNoSe,
            result.Passed);
    }
}
