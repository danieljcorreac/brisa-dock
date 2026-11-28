using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class WeatherTests
{
    static readonly DateTimeOffset Start = new(2026, 11, 28, 14, 0, 0, TimeSpan.FromHours(1));

    sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();

        public void Advance(TimeSpan by) => Now += by;
    }

    [Theory]
    [InlineData(0, WeatherSky.Clear)]
    [InlineData(1, WeatherSky.PartlyCloudy)]
    [InlineData(2, WeatherSky.PartlyCloudy)]
    [InlineData(3, WeatherSky.Cloudy)]
    [InlineData(45, WeatherSky.Fog)]
    [InlineData(48, WeatherSky.Fog)]
    [InlineData(51, WeatherSky.Rain)]
    [InlineData(67, WeatherSky.Rain)]
    [InlineData(81, WeatherSky.Rain)]
    [InlineData(71, WeatherSky.Snow)]
    [InlineData(86, WeatherSky.Snow)]
    [InlineData(95, WeatherSky.Storm)]
    [InlineData(99, WeatherSky.Storm)]
    [InlineData(-1, WeatherSky.Unknown)]
    [InlineData(150, WeatherSky.Unknown)]
    public void Weather_codes_map_to_a_sky_group(int code, WeatherSky expected) =>
        Assert.Equal(expected, WeatherConditions.Sky(code));

    [Theory]
    [InlineData(0, "Despejado")]
    [InlineData(2, "Parcialmente nublado")]
    [InlineData(3, "Nublado")]
    [InlineData(48, "Niebla")]
    [InlineData(55, "Llovizna")]
    [InlineData(63, "Lluvia")]
    [InlineData(75, "Nieve")]
    [InlineData(80, "Chubascos")]
    [InlineData(85, "Nieve")]
    [InlineData(96, "Tormenta")]
    [InlineData(-1, "Tiempo variable")]
    public void Weather_codes_keep_their_persisted_descriptions(int code, string expected) =>
        Assert.Equal(expected, new WeatherReading(10, null, null, code, true, Start).Description);

    [Theory]
    [InlineData(-0.3, 0)]
    [InlineData(-0.5, -1)]
    [InlineData(0.5, 1)]
    [InlineData(17.6, 18)]
    [InlineData(-4.4, -4)]
    [InlineData(double.NaN, 0)]
    public void Degrees_round_without_negative_zero(double value, int expected) =>
        Assert.Equal(expected, WeatherConditions.Degrees(value));

    [Fact]
    public void Negative_zero_formats_without_a_sign() =>
        Assert.Equal("0°", $"{WeatherConditions.Degrees(-0.2)}°");

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, false)]
    [InlineData(31, true)]
    public void Readings_become_stale_after_thirty_minutes(int minutes, bool expected) =>
        Assert.Equal(
            expected,
            WeatherConditions.IsStale(
                new(10, null, null, 0, true, Start),
                Start.AddMinutes(minutes)
            )
        );

    [Theory]
    [InlineData("Madrid", "Madrid", "")]
    [InlineData("  Madrid , España ", "Madrid", "España")]
    [InlineData("Santiago, Chile", "Santiago", "Chile")]
    [InlineData("León, Castilla y León, España", "León", "Castilla y León, España")]
    public void Queries_split_the_city_from_the_qualifier(
        string text,
        string name,
        string qualifier
    ) => Assert.Equal(new WeatherQuery(name, qualifier), WeatherQuery.Parse(text));

    static readonly WeatherLocation[] Santiagos =
    [
        new("Santiago", "Región Metropolitana, Chile", -33.4, -70.6),
        new("Santiago de Compostela", "Galicia, España", 42.9, -8.5),
    ];

    [Fact]
    public void Qualifier_filters_by_region_ignoring_case_and_accents() =>
        Assert.Equal([Santiagos[1]], WeatherQuery.Parse("Santiago, espana").Filter(Santiagos));

    [Fact]
    public void Qualifier_without_matches_keeps_every_place() =>
        Assert.Equal(Santiagos, WeatherQuery.Parse("Santiago, Perú").Filter(Santiagos));

    [Fact]
    public void Query_without_qualifier_keeps_every_place() =>
        Assert.Equal(Santiagos, WeatherQuery.Parse("Santiago").Filter(Santiagos));

    static IReadOnlyList<WeatherLocation> Places(string json)
    {
        using var data = JsonDocument.Parse(json);
        return OpenMeteoWeather.ParsePlaces(data.RootElement, "Madrid");
    }

    [Fact]
    public void Places_read_name_region_and_coordinates() =>
        Assert.Equal(
            [new WeatherLocation("Madrid", "Comunidad de Madrid, España", 40.4, -3.7)],
            Places(
                """{"results":[{"name":"Madrid","admin1":"Comunidad de Madrid","country":"España","latitude":40.4,"longitude":-3.7}]}"""
            )
        );

    [Fact]
    public void Places_without_a_name_use_the_query() =>
        Assert.Equal(
            "Madrid",
            Places("""{"results":[{"latitude":40.4,"longitude":-3.7}]}""")[0].Name
        );

    [Fact]
    public void Places_with_a_non_text_name_use_the_query() =>
        Assert.Equal(
            "Madrid",
            Places("""{"results":[{"name":5,"latitude":40.4,"longitude":-3.7}]}""")[0].Name
        );

    [Theory]
    [InlineData("""{"results":[{"name":"X","longitude":1}]}""")]
    [InlineData("""{"results":[{"name":"X","latitude":"40","longitude":1}]}""")]
    [InlineData("""{"results":[{"name":"X","latitude":95,"longitude":1}]}""")]
    [InlineData("""{"results":["X"]}""")]
    [InlineData("""{"generationtime_ms":0.2}""")]
    [InlineData("""{"results":null}""")]
    [InlineData("""[]""")]
    public void Malformed_places_are_skipped(string json) => Assert.Empty(Places(json));

    [Fact]
    public void Region_omits_missing_parts() =>
        Assert.Equal(
            "Chile",
            Places("""{"results":[{"name":"X","country":"Chile","latitude":1,"longitude":1}]}""")[
                0
            ].Region
        );

    [Fact]
    public void A_fractional_day_flag_does_not_throw()
    {
        using var data = JsonDocument.Parse(
            """{"current":{"temperature_2m":12.5,"weather_code":0,"is_day":1.5}}"""
        );
        Assert.False(OpenMeteoWeather.Parse(data.RootElement, Start).IsDay);
    }

    [Fact]
    public void Schedule_is_due_before_the_first_attempt() =>
        Assert.True(new WeatherSchedule(new TestClock(Start)).IsDue);

    [Fact]
    public void Schedule_waits_the_regular_interval_after_a_success()
    {
        var clock = new TestClock(Start);
        var schedule = new WeatherSchedule(clock);
        schedule.Started();
        schedule.Succeeded();
        clock.Advance(TimeSpan.FromMinutes(14));
        Assert.False(schedule.IsDue);
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.True(schedule.IsDue);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(2, 4)]
    [InlineData(3, 8)]
    [InlineData(4, 15)]
    [InlineData(20, 15)]
    public void Failures_retry_sooner_with_backoff(int failures, int minutes)
    {
        var schedule = new WeatherSchedule(new TestClock(Start));
        for (int i = 0; i < failures; i++)
            schedule.Failed();
        Assert.Equal(TimeSpan.FromMinutes(minutes), schedule.Delay);
    }

    [Fact]
    public void A_failed_attempt_is_due_again_after_two_minutes()
    {
        var clock = new TestClock(Start);
        var schedule = new WeatherSchedule(clock);
        schedule.Started();
        schedule.Failed();
        clock.Advance(TimeSpan.FromMinutes(2));
        Assert.True(schedule.IsDue);
    }

    [Fact]
    public void A_success_clears_the_backoff()
    {
        var schedule = new WeatherSchedule(new TestClock(Start));
        schedule.Failed();
        schedule.Succeeded();
        Assert.Equal(WeatherSchedule.Interval, schedule.Delay);
    }

    [Fact]
    public void Unlock_retries_now_after_a_failure()
    {
        var schedule = new WeatherSchedule(new TestClock(Start));
        schedule.Started();
        schedule.Failed();
        schedule.RetryAfterFailure();
        Assert.True(schedule.IsDue);
    }

    [Fact]
    public void Unlock_does_not_refetch_after_a_success()
    {
        var schedule = new WeatherSchedule(new TestClock(Start));
        schedule.Started();
        schedule.Succeeded();
        schedule.RetryAfterFailure();
        Assert.False(schedule.IsDue);
    }

    [Fact]
    public void Restart_clears_failures_and_is_due()
    {
        var schedule = new WeatherSchedule(new TestClock(Start));
        schedule.Started();
        schedule.Failed();
        schedule.Restart();
        Assert.Equal((true, 0), (schedule.IsDue, schedule.Failures));
    }
}
