using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class QuotaDisplayTests
{
    static readonly DateTimeOffset Now = new(2026, 12, 3, 16, 30, 0, TimeSpan.FromHours(1));

    static UsageSnapshot Reading(
        ConnectionState state,
        DateTimeOffset? updated,
        params QuotaWindow[] windows
    ) => new(WidgetIds.Claude, state, "", "fixture", updated, windows);

    static QuotaWindow Session(double percent = 40, DateTimeOffset? reset = null) =>
        new(QuotaWindows.Session, percent, reset ?? Now.AddHours(2), 300);

    [Theory]
    [InlineData(0, QuotaLevel.Low)]
    [InlineData(59.9, QuotaLevel.Low)]
    [InlineData(60, QuotaLevel.Medium)]
    [InlineData(84.9, QuotaLevel.Medium)]
    [InlineData(85, QuotaLevel.High)]
    [InlineData(100, QuotaLevel.High)]
    [InlineData(130, QuotaLevel.High)]
    [InlineData(-5, QuotaLevel.Low)]
    [InlineData(double.NaN, QuotaLevel.Low)]
    public void Quota_level_follows_the_usage_thresholds(double percent, QuotaLevel expected) =>
        Assert.Equal(expected, QuotaDisplay.Level(percent));

    [Fact]
    public void The_red_level_starts_with_the_near_limit_warning() =>
        Assert.Equal(
            QuotaDisplay.NearLimit(QuotaDisplay.NearLimitPercent),
            QuotaDisplay.Level(QuotaDisplay.NearLimitPercent) == QuotaLevel.High
        );

    [Fact]
    public void A_fresh_connected_reading_is_current() =>
        Assert.Equal(
            QuotaDisplayState.Current,
            QuotaDisplay.StateOf(Reading(ConnectionState.Connected, Now, Session()), Now)
        );

    [Fact]
    public void A_connected_reading_older_than_fifteen_minutes_is_previous() =>
        Assert.Equal(
            QuotaDisplayState.Previous,
            QuotaDisplay.StateOf(
                Reading(ConnectionState.Connected, Now.AddMinutes(-16), Session()),
                Now
            )
        );

    [Fact]
    public void Loading_over_a_recent_reading_keeps_it_current() =>
        Assert.Equal(
            QuotaDisplayState.Current,
            QuotaDisplay.StateOf(
                Reading(ConnectionState.Loading, Now.AddMinutes(-4), Session()),
                Now
            )
        );

    [Fact]
    public void Loading_over_an_old_reading_is_previous() =>
        Assert.Equal(
            QuotaDisplayState.Previous,
            QuotaDisplay.StateOf(
                Reading(ConnectionState.Loading, Now.AddMinutes(-20), Session()),
                Now
            )
        );

    [Fact]
    public void Loading_over_an_expired_window_is_previous() =>
        Assert.Equal(
            QuotaDisplayState.Previous,
            QuotaDisplay.StateOf(
                Reading(ConnectionState.Loading, Now.AddMinutes(-2), Session(reset: Now)),
                Now
            )
        );

    [Fact]
    public void Loading_over_a_reading_without_time_is_previous() =>
        Assert.Equal(
            QuotaDisplayState.Previous,
            QuotaDisplay.StateOf(Reading(ConnectionState.Loading, null, Session()), Now)
        );

    [Fact]
    public void An_error_that_keeps_percentages_is_previous() =>
        Assert.Equal(
            QuotaDisplayState.Previous,
            QuotaDisplay.StateOf(Reading(ConnectionState.Error, Now, Session()), Now)
        );

    [Theory]
    [InlineData(ConnectionState.Loading, QuotaDisplayState.Loading)]
    [InlineData(ConnectionState.Error, QuotaDisplayState.Error)]
    [InlineData(ConnectionState.Unavailable, QuotaDisplayState.Unavailable)]
    [InlineData(ConnectionState.Connected, QuotaDisplayState.Unavailable)]
    [InlineData(ConnectionState.Stale, QuotaDisplayState.Unavailable)]
    [InlineData(ConnectionState.Disconnected, QuotaDisplayState.Disconnected)]
    public void States_without_percentages_never_show_a_reading(
        ConnectionState state,
        QuotaDisplayState expected
    ) => Assert.Equal(expected, QuotaDisplay.StateOf(Reading(state, Now), Now));

    [Theory]
    [InlineData(84.9, false)]
    [InlineData(85, true)]
    [InlineData(100, true)]
    public void Near_limit_starts_at_eighty_five_percent(double percent, bool expected) =>
        Assert.Equal(expected, QuotaDisplay.NearLimit(percent));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(59, 0)]
    [InlineData(18 * 60 + 30, 18)]
    public void Age_counts_whole_minutes(int seconds, int expected) =>
        Assert.Equal(
            expected,
            QuotaDisplay.AgeMinutes(
                Reading(ConnectionState.Connected, Now.AddSeconds(-seconds)),
                Now
            )
        );

    [Fact]
    public void Age_is_unknown_without_a_reading_time() =>
        Assert.Null(QuotaDisplay.AgeMinutes(Reading(ConnectionState.Connected, null), Now));

    [Theory]
    // minutes until reset, expected days, hours, minutes, day
    [InlineData(130, 0, 2, 10, ResetDay.Today)]
    [InlineData(25, 0, 0, 25, ResetDay.Today)]
    [InlineData(8 * 60, 0, 8, 0, ResetDay.Tomorrow)]
    [InlineData(28 * 60, 1, 4, 0, ResetDay.Tomorrow)]
    [InlineData(3 * 1440, 3, 0, 0, ResetDay.Later)]
    public void Countdown_splits_the_time_left(
        int minutes,
        int days,
        int hours,
        int rest,
        ResetDay day
    )
    {
        var countdown = QuotaDisplay.Countdown(Session(reset: Now.AddMinutes(minutes)), Now);
        Assert.Equal(
            (days, hours, rest, day),
            (
                countdown!.Value.Days,
                countdown.Value.Hours,
                countdown.Value.Minutes,
                countdown.Value.Day
            )
        );
    }

    [Fact]
    public void Countdown_rounds_up_partial_minutes() =>
        Assert.Equal(
            3,
            QuotaDisplay.Countdown(Session(reset: Now.AddSeconds(150)), Now)!.Value.Minutes
        );

    [Fact]
    public void Countdown_shows_the_midnight_boundary_as_the_next_minute() =>
        Assert.Equal(
            new DateTimeOffset(2026, 12, 4, 0, 0, 0, Now.Offset),
            QuotaDisplay
                .Countdown(
                    Session(reset: new DateTimeOffset(2026, 12, 3, 23, 59, 59, 999, Now.Offset)),
                    Now
                )!
                .Value.At
        );

    [Fact]
    public void Countdown_uses_the_offset_of_now() =>
        Assert.Equal(
            Now.Offset,
            QuotaDisplay
                .Countdown(Session(reset: Now.UtcDateTime.AddHours(1)), Now)!
                .Value.At.Offset
        );

    [Fact]
    public void An_expired_window_has_no_countdown() =>
        Assert.Null(QuotaDisplay.Countdown(Session(reset: Now.AddMinutes(-1)), Now));

    [Fact]
    public void A_window_without_reset_has_no_countdown() =>
        Assert.Null(QuotaDisplay.Countdown(new(QuotaWindows.Week, 10, null, 10080), Now));

    [Fact]
    public void Next_reset_is_the_earliest_upcoming_one()
    {
        var week = new QuotaWindow(QuotaWindows.Week, 10, Now.AddDays(2), 10080);
        var session = Session(reset: Now.AddHours(1));
        Assert.Same(session, QuotaDisplay.NextReset([week, session], Now)!.Value.Window);
    }

    [Fact]
    public void Next_reset_skips_expired_windows()
    {
        var week = new QuotaWindow(QuotaWindows.Week, 10, Now.AddDays(2), 10080);
        Assert.Same(
            week,
            QuotaDisplay.NextReset([Session(reset: Now.AddHours(-1)), week], Now)!.Value.Window
        );
    }

    [Fact]
    public void Next_change_is_the_next_minute_by_default() =>
        Assert.Equal(
            Now.AddMinutes(1),
            QuotaDisplay.NextChange(
                Reading(ConnectionState.Connected, Now, Session()),
                Now.AddSeconds(20)
            )
        );

    [Fact]
    public void Next_change_is_when_the_reading_stops_being_current()
    {
        var reading = Reading(
            ConnectionState.Connected,
            Now.AddMinutes(-15).AddSeconds(10),
            Session()
        );
        var next = QuotaDisplay.NextChange(reading, Now);
        Assert.Equal(
            (QuotaDisplayState.Current, QuotaDisplayState.Previous),
            (QuotaDisplay.StateOf(reading, next.AddTicks(-1)), QuotaDisplay.StateOf(reading, next))
        );
    }

    [Fact]
    public void Next_change_is_a_reset_within_the_minute() =>
        Assert.Equal(
            Now.AddSeconds(30),
            QuotaDisplay.NextChange(
                Reading(ConnectionState.Connected, Now, Session(reset: Now.AddSeconds(30))),
                Now
            )
        );

    static string[] Columns(params QuotaWindow[] windows) =>
        QuotaDisplay.AggregateColumns(windows).Select(w => w?.Label ?? "-").ToArray();

    [Fact]
    public void Aggregate_columns_follow_the_window_kinds() =>
        Assert.Equal(
            ["Sesión", "Semana", "Fable"],
            Columns(
                new(QuotaWindows.Fable, 1, null, 10080),
                new(QuotaWindows.Week, 2, null, 10080),
                Session()
            )
        );

    [Fact]
    public void Aggregate_columns_recognise_a_session_by_duration() =>
        Assert.Equal(["5 h", "-", "-"], Columns(new QuotaWindow("5 h", 1, null, 300)));

    [Fact]
    public void Aggregate_columns_recognise_a_session_label_without_duration() =>
        Assert.Equal(["Sesión", "-", "-"], Columns(new QuotaWindow(QuotaWindows.Session, 1, null)));

    [Fact]
    public void Aggregate_columns_keep_unmatched_codex_windows_by_position() =>
        Assert.Equal(
            ["2 h", "Día", "-"],
            Columns(new("2 h", 1, null, 120), new(QuotaWindows.Day, 2, null, 1440))
        );

    [Fact]
    public void Aggregate_columns_put_an_unmatched_window_in_the_first_free_column() =>
        Assert.Equal(
            ["Día", "Semana", "-"],
            Columns(new(QuotaWindows.Week, 2, null, 10080), new(QuotaWindows.Day, 1, null, 1440))
        );

    [Fact]
    public void Aggregate_columns_never_place_another_window_under_fable() =>
        Assert.Equal(
            ["Sesión", "Semana", "-"],
            Columns(Session(), new(QuotaWindows.Week, 2, null, 10080), new("Otra cuota", 3, null))
        );

    [Fact]
    public void Aggregate_columns_keep_the_first_window_of_a_kind() =>
        Assert.Equal(40, QuotaDisplay.AggregateColumns([Session(40), Session(90)])[0]!.UsedPercent);

    [Theory]
    [InlineData(QuotaWindows.Session, null, QuotaWindowKind.Session)]
    [InlineData("5 h", 300, QuotaWindowKind.Session)]
    [InlineData(QuotaWindows.Week, null, QuotaWindowKind.Week)]
    [InlineData("Opus", 10080, QuotaWindowKind.Week)]
    [InlineData(QuotaWindows.Fable, 10080, QuotaWindowKind.Fable)]
    [InlineData(QuotaWindows.Day, 1440, QuotaWindowKind.Other)]
    [InlineData("2 h", 120, QuotaWindowKind.Other)]
    public void Display_kind_uses_duration_before_label(
        string label,
        int? minutes,
        QuotaWindowKind expected
    ) => Assert.Equal(expected, QuotaWindows.DisplayKind(new(label, 1, null, minutes)));

    [Theory]
    [InlineData(QuotaWindows.Session, QuotaWindowKind.Session)]
    [InlineData(QuotaWindows.Week, QuotaWindowKind.Week)]
    [InlineData(QuotaWindows.Fable, QuotaWindowKind.Fable)]
    [InlineData(QuotaWindows.ShortSession, QuotaWindowKind.Other)]
    [InlineData(QuotaWindows.Day, QuotaWindowKind.Other)]
    public void Kind_of_reads_the_stored_label(string label, QuotaWindowKind expected) =>
        Assert.Equal(expected, QuotaWindows.KindOf(label));
}
