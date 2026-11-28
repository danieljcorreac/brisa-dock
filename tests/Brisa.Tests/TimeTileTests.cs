using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class TimeTileTests
{
    // Progress -----------------------------------------------------------------------------

    [Theory]
    [InlineData(ProgressPeriod.Day, "2026-11-19 10:00:00", 41.7)]
    [InlineData(ProgressPeriod.Day, "2026-11-19 10:00:30", 41.7)]
    [InlineData(ProgressPeriod.Month, "2026-11-16 00:00:00", 50.0)]
    [InlineData(ProgressPeriod.Year, "2026-07-02 12:00:00", 50)]
    [InlineData(ProgressPeriod.Year, "2026-01-01 00:00:00", 0)]
    public void Progress_is_rounded_to_the_shown_precision(
        ProgressPeriod period,
        string now,
        double expected
    ) => Assert.Equal(expected, CalendarProgress.Displayed(period, DateTime.Parse(now)));

    [Fact]
    public void Ticks_within_one_shown_step_keep_the_same_value()
    {
        var first = new DateTime(2026, 11, 19, 10, 0, 0);
        Assert.Equal(
            CalendarProgress.Displayed(ProgressPeriod.Day, first),
            CalendarProgress.Displayed(ProgressPeriod.Day, first.AddSeconds(30))
        );
    }

    [Theory]
    [InlineData(ProgressPeriod.Day, "2026-11-19 18:48:00", "05:12:00")]
    [InlineData(ProgressPeriod.Month, "2026-11-28 12:00:00", "2.12:00:00")]
    [InlineData(ProgressPeriod.Year, "2026-11-27 00:00:00", "35.00:00:00")]
    [InlineData(ProgressPeriod.Month, "2026-12-31 23:00:00", "01:00:00")]
    public void Remaining_time_runs_to_the_next_period(
        ProgressPeriod period,
        string now,
        string expected
    ) =>
        Assert.Equal(
            TimeSpan.Parse(expected),
            CalendarProgress.Remaining(period, DateTime.Parse(now))
        );

    [Theory]
    [InlineData("35.00:00:00", 35, ProgressUnit.Day)]
    [InlineData("1.00:00:00", 1, ProgressUnit.Day)]
    [InlineData("23:59:00", 23, ProgressUnit.Hour)]
    [InlineData("01:00:00", 1, ProgressUnit.Hour)]
    [InlineData("00:59:01", 60, ProgressUnit.Minute)]
    [InlineData("00:00:20", 1, ProgressUnit.Minute)]
    [InlineData("00:00:00", 0, ProgressUnit.Minute)]
    public void Remaining_time_uses_its_largest_whole_unit(
        string remaining,
        int amount,
        ProgressUnit unit
    ) => Assert.Equal((amount, unit), CalendarProgress.Coarse(TimeSpan.Parse(remaining)));

    [Fact]
    public void Day_progress_follows_the_wall_clock_on_a_daylight_saving_day()
    {
        // 29 March 2026 has 23 hours in Madrid. Progress and time left use wall-clock time:
        // noon reads 50 % and 12 hours are left, although only 11 real hours remain.
        var noon = new DateTime(2026, 3, 29, 12, 0, 0);
        Assert.Equal(50, CalendarProgress.Displayed(ProgressPeriod.Day, noon));
        Assert.Equal(TimeSpan.FromHours(12), CalendarProgress.Remaining(ProgressPeriod.Day, noon));
    }

    [Fact]
    public void The_last_year_has_an_end()
    {
        Assert.Equal(
            DateTime.MaxValue,
            CalendarProgress.End(ProgressPeriod.Year, new DateTime(9999, 6, 1))
        );
    }

    // World time ---------------------------------------------------------------------------

    [Theory]
    [InlineData(9, 1)]
    [InlineData(1, 0)]
    [InlineData(-21, -1)]
    public void World_time_reports_the_day_difference(int hours, int expected)
    {
        var local = new DateTimeOffset(2026, 11, 19, 20, 0, 0, TimeSpan.FromHours(1));
        var world = new DateTimeOffset(local.DateTime.AddHours(hours), TimeSpan.Zero);
        Assert.Equal(expected, WorldClock.DayOffset(world, local));
    }

    [Theory]
    [InlineData(0, 0, "UTC")]
    [InlineData(9, 0, "UTC+09:00")]
    [InlineData(-3, -30, "UTC−03:30")]
    [InlineData(5, 45, "UTC+05:45")]
    public void Offsets_are_labelled_against_utc(int hours, int minutes, string expected) =>
        Assert.Equal(expected, WorldClock.OffsetLabel(new TimeSpan(hours, minutes, 0)));

    [Theory]
    [InlineData("Asia/Tokyo", "Tokyo")]
    [InlineData("America/Argentina/Buenos_Aires", "Buenos Aires")]
    [InlineData("Etc/GMT+5", "GMT+5")]
    public void Iana_ids_give_their_city(string iana, string expected) =>
        Assert.Equal(expected, WorldClock.PlaceFromIana(iana));

    [Theory]
    [InlineData("(UTC+09:00) Osaka, Sapporo, Tokio", "Osaka")]
    [InlineData("(UTC-05:00) Hora del este (EE. UU. y Canadá)", "Hora del este")]
    [InlineData("Coordinated Universal Time", "Coordinated Universal Time")]
    public void Display_names_give_their_first_place(string display, string expected) =>
        Assert.Equal(expected, WorldClock.PlaceFromDisplayName(display));

    [Theory]
    [InlineData("UTC", "UTC")]
    [InlineData("Tokyo Standard Time", "Tokyo")]
    [InlineData("Asia/Tokyo", "Tokyo")]
    public void System_zones_get_a_short_place(string id, string expected) =>
        Assert.Equal(expected, WorldClock.Place(TimeZoneInfo.FindSystemTimeZoneById(id)));

    [Theory]
    [InlineData("ES", "Madrid")]
    [InlineData("FR", "Paris")]
    public void A_region_picks_its_own_city_for_a_shared_zone(string region, string expected) =>
        Assert.Equal(
            expected,
            WorldClock.Place(TimeZoneInfo.FindSystemTimeZoneById("Romance Standard Time"), region)
        );

    [Fact]
    public void A_region_without_its_own_mapping_keeps_the_zone_city() =>
        Assert.Equal(
            "Tokyo",
            WorldClock.Place(TimeZoneInfo.FindSystemTimeZoneById("Tokyo Standard Time"), "ES")
        );
}
