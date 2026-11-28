using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageHistoryTests
{
    static QuotaSample[] TrendFixture(DateTimeOffset at) =>
        [
            new("claude", "weekly", 10, at, at.AddDays(1)),
            new("claude", "weekly", 20, at.AddMinutes(1), at.AddDays(1)),
            new("claude", "weekly", 5, at.AddMinutes(2), at.AddDays(8)),
            new("claude", "weekly", double.NaN, at.AddMinutes(3), null),
            new("codex", "weekly", 90, at, null),
        ];

    static UsageSnapshot RealFixture(DateTimeOffset at) =>
        new(
            "claude",
            ConnectionState.Connected,
            "",
            "fixture",
            at,
            [new("5 h", 80, at.AddHours(2))]
        );

    [Fact]
    public void Trend_orders_real_readings_and_splits_at_reset_changes()
    {
        var trendFixture = TrendFixture(DateTimeOffset.UtcNow);
        var trendSegments = UsageHistory.Trend(trendFixture.Reverse(), "claude", "weekly");
        Assert.True(
            trendSegments.Count == 2
                && trendSegments[0].Count == 2
                && trendSegments[1].Single().UsedPercent == 5,
            "Quota trend orders real readings and splits at reset changes without mixing providers or invalid values"
        );
    }

    [Fact]
    public void Empty_and_single_reading_trends_do_not_manufacture_a_curve()
    {
        var trendFixture = TrendFixture(DateTimeOffset.UtcNow);
        Assert.True(
            UsageHistory.Trend([], "claude", "weekly").Count == 0
                && UsageHistory.Trend(trendFixture.Take(1), "claude", "weekly").Single().Count == 1,
            "Empty and single-reading quota trends preserve missing data without manufacturing a curve"
        );
    }

    [Fact]
    public void Trend_bounds_retained_points()
    {
        var trendAt = DateTimeOffset.UtcNow;
        Assert.True(
            UsageHistory
                .Trend(
                    Enumerable
                        .Range(0, 100)
                        .Select(i => new QuotaSample(
                            "claude",
                            "weekly",
                            i,
                            trendAt.AddMinutes(i),
                            null
                        )),
                    "claude",
                    "weekly"
                )
                .SelectMany(s => s)
                .Count() == 80,
            "Quota chart bounds retained points while preserving chronological order"
        );
    }

    static readonly DateTimeOffset TrendAt = new(2026, 12, 3, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Trend_keeps_the_newest_eighty_points() =>
        Assert.Equal(
            20,
            UsageHistory
                .Trend(
                    Enumerable
                        .Range(0, 100)
                        .Select(i => new QuotaSample(
                            "claude",
                            "weekly",
                            i,
                            TrendAt.AddMinutes(i),
                            null
                        )),
                    "claude",
                    "weekly"
                )[0][0]
                .UsedPercent
        );

    [Fact]
    public void Trend_splits_when_the_source_changes() =>
        Assert.Equal(
            2,
            UsageHistory
                .Trend(
                    [
                        new("claude", "weekly", 10, TrendAt, null, "A"),
                        new("claude", "weekly", 20, TrendAt.AddMinutes(1), null, "B"),
                    ],
                    "claude",
                    "weekly"
                )
                .Count
        );

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    [InlineData(double.PositiveInfinity)]
    public void Trend_leaves_out_impossible_percentages(double percent) =>
        Assert.Empty(
            UsageHistory.Trend(
                [new("claude", "weekly", percent, TrendAt, null)],
                "claude",
                "weekly"
            )
        );

    [Fact]
    public void Trend_keeps_one_reading_per_time_and_reset() =>
        Assert.Single(
            UsageHistory
                .Trend(
                    [
                        new("claude", "weekly", 10, TrendAt, null),
                        new("claude", "weekly", 10, TrendAt, null),
                    ],
                    "claude",
                    "weekly"
                )
                .Single()
        );

    [Fact]
    public void History_avoids_duplicate_unchanged_readings()
    {
        var history = new List<QuotaSample>();
        var historyTime = DateTimeOffset.UtcNow;
        var realFixture = RealFixture(historyTime);
        Assert.True(
            UsageHistory.Append(history, realFixture, historyTime)
                && !UsageHistory.Append(history, realFixture, historyTime.AddMinutes(2))
                && history.Count == 1,
            "Quota history avoids duplicate unchanged readings"
        );
    }

    [Fact]
    public void History_never_records_disconnected_or_stale_readings_as_fresh()
    {
        var history = new List<QuotaSample>();
        var historyTime = DateTimeOffset.UtcNow;
        var realFixture = RealFixture(historyTime);
        Assert.True(UsageHistory.Append(history, realFixture, historyTime));
        Assert.True(
            !UsageHistory.Append(
                history,
                realFixture with
                {
                    State = ConnectionState.Error,
                },
                historyTime
            ) && !UsageHistory.Append(history, realFixture, historyTime.AddMinutes(20)),
            "Quota history never records disconnected or stale readings as fresh"
        );
    }

    [Fact]
    public void Alert_identity_changes_at_a_new_reset_window()
    {
        var historyTime = DateTimeOffset.UtcNow;
        var realFixture = RealFixture(historyTime);
        Assert.True(
            UsageHistory.AlertKey("claude", realFixture.Windows[0])
                != UsageHistory.AlertKey(
                    "claude",
                    realFixture.Windows[0] with
                    {
                        ResetsAt = historyTime.AddHours(3),
                    }
                ),
            "Quota alert identity changes at a new reset window"
        );
    }
}
