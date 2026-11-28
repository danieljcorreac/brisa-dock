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

    // Zones with a fixed display name, so the result does not depend on the Windows language.
    static TimeZoneInfo Zone(string id, int hours, string displayName) =>
        TimeZoneInfo.CreateCustomTimeZone(id, TimeSpan.FromHours(hours), displayName, displayName);

    [Fact]
    public void The_utc_zone_is_called_utc() =>
        Assert.Equal("UTC", WorldClock.Place(TimeZoneInfo.FindSystemTimeZoneById("UTC")));

    [Theory]
    [InlineData("(UTC+09:00) Osaka, Sapporo, Tokyo", "Tokyo")]
    [InlineData("(UTC+09:00) Osaka, Sapporo, Tokio", "Tokio")]
    public void A_windows_zone_gets_its_city_as_the_display_name_spells_it(
        string displayName,
        string expected
    ) => Assert.Equal(expected, WorldClock.Place(Zone("Tokyo Standard Time", 9, displayName)));

    [Fact]
    public void A_city_missing_from_the_display_name_keeps_the_iana_spelling() =>
        Assert.Equal(
            "London",
            WorldClock.Place(
                Zone("GMT Standard Time", 0, "(UTC+00:00) Dublín, Edimburgo, Lisboa, Londres")
            )
        );

    [Theory]
    [InlineData("ES", "Madrid")]
    [InlineData("FR", "París")]
    public void A_region_picks_its_own_city_for_a_shared_zone(string region, string expected) =>
        Assert.Equal(
            expected,
            WorldClock.Place(
                Zone("Romance Standard Time", 1, "(UTC+01:00) Bruselas, Copenhague, Madrid, París"),
                region
            )
        );

    [Fact]
    public void A_region_without_its_own_mapping_keeps_the_zone_city() =>
        Assert.Equal(
            "Tokyo",
            WorldClock.Place(
                Zone("Tokyo Standard Time", 9, "(UTC+09:00) Osaka, Sapporo, Tokyo"),
                "ES"
            )
        );

    [Theory]
    [InlineData("Tokyo", "(UTC+09:00) Osaka, Sapporo, Tokio", "Tokio")]
    [InlineData("Paris", "(UTC+01:00) Bruselas, Copenhague, Madrid, París", "París")]
    [InlineData("Madrid", "(UTC+01:00) Bruselas, Copenhague, Madrid, París", "Madrid")]
    [InlineData("Sydney", "(UTC+10:00) Canberra, Melbourne, Sídney", "Sídney")]
    [InlineData("Moscow", "(UTC+03:00) Moscú, San Petersburgo", "Moscú")]
    [InlineData("Bogota", "(UTC-05:00) Bogotá, Lima, Quito, Río Branco", "Bogotá")]
    public void A_display_name_gives_its_spelling_of_the_city(
        string city,
        string displayName,
        string expected
    ) => Assert.Equal(expected, WorldClock.DisplaySpelling(city, displayName));

    [Theory]
    [InlineData("London", "(UTC+00:00) Dublín, Edimburgo, Lisboa, Londres")]
    [InlineData("New York", "(UTC-05:00) Hora del este (EE. UU. y Canadá)")]
    [InlineData("Lima", "(UTC-05:00) Bogotá, Quito, Río Branco")]
    public void A_display_name_without_the_city_gives_no_spelling(
        string city,
        string displayName
    ) => Assert.Null(WorldClock.DisplaySpelling(city, displayName));
}
