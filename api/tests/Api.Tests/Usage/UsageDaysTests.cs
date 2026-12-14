using Asistente.Api.Usage;

namespace Asistente.Api.Tests.Usage;

/// <summary>The per-day series has one entry per day of the range, with 0 on days without usage.</summary>
public class UsageDaysTests
{
    private static DateTime Day(int year, int month, int day) => new(year, month, day, 0, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Default_range_is_the_last_thirty_days_including_today()
    {
        var now = new DateTimeOffset(2026, 12, 14, 18, 30, 0, TimeSpan.Zero);

        var range = DayRange.Resolve(null, null, now);

        Assert.Equal(new DateOnly(2026, 12, 14), range.Last);
        Assert.Equal(new DateOnly(2026, 11, 15), range.First);
        Assert.Equal(30, range.Days);
        Assert.Equal(Day(2026, 12, 15), range.EndExclusive);
    }

    [Fact]
    public void Times_are_dropped_from_the_bounds()
    {
        var range = DayRange.Resolve(new DateTime(2026, 12, 1, 23, 59, 0, DateTimeKind.Utc), new DateTime(2026, 12, 3, 1, 0, 0, DateTimeKind.Utc), DateTimeOffset.UnixEpoch);

        Assert.Equal(new DateOnly(2026, 12, 1), range.First);
        Assert.Equal(new DateOnly(2026, 12, 3), range.Last);
    }

    [Fact]
    public void Days_without_usage_are_filled_with_zero_in_order()
    {
        var range = new DayRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 5));
        UsageByDayDto[] found =
        [
            new(Day(2026, 12, 4), 2, 0.010000m),
            new(Day(2026, 12, 2), 1, 0.003500m),
        ];

        var days = UsageReport.FillDays(range, found);

        Assert.Equal(5, days.Count);
        Assert.Equal([Day(2026, 12, 1), Day(2026, 12, 2), Day(2026, 12, 3), Day(2026, 12, 4), Day(2026, 12, 5)], days.Select(d => d.Day));
        Assert.Equal([0, 1, 0, 2, 0], days.Select(d => d.Questions));
        Assert.Equal([0m, 0.0035m, 0m, 0.01m, 0m], days.Select(d => d.CostUsd));
        Assert.All(days, d => Assert.Equal(DateTimeKind.Utc, d.Day.Kind));
    }

    [Fact]
    public void Range_with_no_usage_is_all_zero()
    {
        var range = new DayRange(new DateOnly(2026, 12, 1), new DateOnly(2026, 12, 3));

        var days = UsageReport.FillDays(range, []);

        Assert.Equal(3, days.Count);
        Assert.All(days, d => Assert.Equal(0, d.Questions));
    }

    [Fact]
    public void Inverted_range_produces_no_days()
    {
        var range = new DayRange(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 1));

        Assert.Empty(UsageReport.FillDays(range, []));
    }
}
