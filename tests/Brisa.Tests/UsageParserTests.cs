using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageParserTests
{
    const string CodexBothWindows =
        """{"rateLimits":{"primary":{"usedPercent":23,"windowDurationMins":300,"resetsAt":2000},"secondary":{"usedPercent":61,"windowDurationMins":10080,"resetsAt":5000}}}""";

    const string ClaudeStatusLineWindows =
        """{"rate_limits":{"five_hour":{"used_percentage":12.5,"resets_at":3000},"seven_day":{"used_percentage":76,"resets_at":5000}},"session_id":"private","transcript_path":"private"}""";

    static UsageSnapshot Codex(string text)
    {
        using var json = JsonDocument.Parse(text);
        return UsageParser.Codex(json.RootElement, DateTimeOffset.FromUnixTimeSeconds(1000));
    }

    static UsageSnapshot Claude(string text)
    {
        using var json = JsonDocument.Parse(text);
        return UsageParser.ClaudeStatusLine(
            json.RootElement,
            DateTimeOffset.FromUnixTimeSeconds(1000)
        );
    }

    [Fact]
    public void Display_reset_rounds_without_delaying_expiry()
    {
        var midnightReset = DateTimeOffset.Parse("2026-11-21T22:59:59.999+00:00");
        var midnightWindow = new QuotaWindow("Semana", 67, midnightReset);
        Assert.True(
            midnightWindow.DisplayReset == DateTimeOffset.Parse("2026-11-21T23:00:00Z")
                && midnightWindow.Expired(midnightReset),
            "Reset display rounds the minute boundary without delaying actual expiry"
        );
    }

    [Fact]
    public void Display_reset_does_not_fabricate_or_shift_dates()
    {
        Assert.True(
            new QuotaWindow("Sesión", 2, null).DisplayReset == null
                && new QuotaWindow(
                    "Semana",
                    67,
                    DateTimeOffset.Parse("2026-11-21T23:00:00Z")
                ).DisplayReset == DateTimeOffset.Parse("2026-11-21T23:00:00Z"),
            "Missing or exact-minute reset dates are not fabricated or shifted"
        );
    }

    [Fact]
    public void Direct_parser_preserves_quota_windows_without_a_model_id()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        using var directJson = JsonDocument.Parse(UsageFixtures.DirectQuotaPayload(directNow));
        var directParsed = UsageParser.ClaudeDirect(directJson.RootElement, directNow);
        Assert.True(
            directParsed
                .Windows.Select(w => w.UsedPercent)
                .SequenceEqual(new double[] { 2, 67, 26 })
                && directParsed.Windows[2].Label == "Fable"
                && directParsed.Windows.All(w => w.ResetsAt.HasValue),
            "Direct Desktop parser preserves session, week and Fable quotas with reset dates even when model ID is null"
        );
    }

    [Fact]
    public void Direct_parser_accepts_named_limits_without_duplicates()
    {
        var directNow = DateTimeOffset.UnixEpoch;
        using var limitsOnlyJson = JsonDocument.Parse(
            JsonSerializer.Serialize(
                new
                {
                    limits = new[]
                    {
                        new
                        {
                            kind = "session",
                            percent = 3,
                            resets_at = directNow.AddHours(5),
                        },
                        new
                        {
                            kind = "weekly_all",
                            percent = 68,
                            resets_at = directNow.AddDays(7),
                        },
                    },
                }
            )
        );
        Assert.True(
            UsageParser
                .ClaudeDirect(limitsOnlyJson.RootElement, directNow)
                .Windows.Select(w => w.UsedPercent)
                .SequenceEqual(new double[] { 3, 68 }),
            "Direct parser accepts named limits without duplicating legacy windows"
        );
    }

    [Fact]
    public void Direct_parser_rejects_malformed_and_invalid_percentages()
    {
        using var malformedQuotaJson = JsonDocument.Parse(
            "{\"five_hour\":{\"utilization\":101},\"limits\":[null,{\"kind\":\"weekly_scoped\",\"percent\":-1}]}"
        );
        Assert.True(
            UsageParser
                .ClaudeDirect(malformedQuotaJson.RootElement, DateTimeOffset.UnixEpoch)
                .Windows.Count == 0,
            "Direct parser rejects malformed and invalid percentages without inventing missing Fable usage"
        );
    }

    [Fact]
    public void Codex_parser_reads_windows_and_percentages()
    {
        var quota = Codex(CodexBothWindows);
        Assert.True(
            quota.State == ConnectionState.Connected
                && quota.Windows.Count == 2
                && quota.Windows[0].UsedPercent == 23
                && quota.Windows[1].Label == "Semana",
            "Codex windows and percentages"
        );
    }

    [Theory]
    [InlineData(2001, "Expired quota is stale, never reset to zero")]
    [InlineData(1950, "Old readings are marked stale")]
    public void Codex_readings_become_stale_instead_of_resetting(long seconds, string reason)
    {
        var quota = Codex(CodexBothWindows);
        Assert.True(
            quota.WithFreshness(DateTimeOffset.FromUnixTimeSeconds(seconds)).State
                == ConnectionState.Stale,
            reason
        );
    }

    [Fact]
    public void Codex_parser_prefers_the_named_bucket_over_the_legacy_view()
    {
        var multi = Codex(
            """{"rateLimitsByLimitId":{"codex":{"primary":{"usedPercent":42,"windowDurationMins":60,"resetsAt":9999}}},"rateLimits":{"primary":{"usedPercent":5}}}"""
        );
        Assert.True(
            multi.Windows[0].UsedPercent == 42,
            "Prefer Codex named bucket over legacy view"
        );
    }

    [Fact]
    public void Codex_null_quota_is_unavailable()
    {
        Assert.True(
            Codex("""{"rateLimits":null}""").State == ConnectionState.Unavailable,
            "Null quota is unavailable"
        );
    }

    [Fact]
    public void Codex_parser_rejects_invalid_percentages()
    {
        Assert.True(
            Codex(
                """{"rateLimits":{"primary":{"usedPercent":null},"secondary":{"usedPercent":101}}}"""
            ).Windows.Count == 0,
            "Reject invalid percentages"
        );
    }

    [Fact]
    public void Claude_status_line_reads_official_fields()
    {
        var claude = Claude(ClaudeStatusLineWindows);
        Assert.True(
            claude.Windows.Count == 2
                && claude.Windows[0].UsedPercent == 12.5
                && claude.Source.Contains("statusLine"),
            "Claude official statusLine fields"
        );
    }

    [Fact]
    public void Claude_snapshot_excludes_session_and_transcript_metadata()
    {
        Assert.True(
            !JsonSerializer.Serialize(Claude(ClaudeStatusLineWindows)).Contains("private"),
            "Snapshot excludes session and transcript metadata"
        );
    }

    [Fact]
    public void Claude_windows_are_independent_and_reset_may_be_unknown()
    {
        Assert.True(
            Claude(
                """{"rate_limits":{"five_hour":null,"seven_day":{"used_percentage":0,"resets_at":null}}}"""
            ).Windows.Count == 1,
            "Independent Claude windows and unknown reset"
        );
    }

    [Fact]
    public void Claude_missing_data_is_unavailable_not_zero_usage()
    {
        Assert.True(
            Claude("{}").State == ConnectionState.Unavailable,
            "Missing data is unavailable, not zero usage"
        );
    }

    [Fact]
    public void Unexpected_json_shapes_do_not_crash_parsers()
    {
        Assert.True(
            Claude("null").State == ConnectionState.Unavailable
                && Codex("[]").State == ConnectionState.Unavailable,
            "Unexpected JSON shapes do not crash parsers"
        );
    }

    [Fact]
    public void Weather_parser_reads_current_and_daily_fields_with_a_wmo_description()
    {
        using var weatherJson = JsonDocument.Parse(
            """{"current":{"temperature_2m":18.4,"weather_code":2,"is_day":1},"daily":{"temperature_2m_max":[21.5],"temperature_2m_min":[11.2]}}"""
        );
        var reading = OpenMeteoWeather.Parse(weatherJson.RootElement, DateTimeOffset.Now);
        Assert.True(
            reading.Temperature == 18.4
                && reading.Low == 11.2
                && reading.High == 21.5
                && reading.Description == "Parcialmente nublado",
            "Weather current and daily fields with WMO description"
        );
    }

    [Fact]
    public void Weather_parser_keeps_missing_forecast_data_unknown()
    {
        using var weatherJson = JsonDocument.Parse(
            """{"current":{"temperature_2m":-2,"weather_code":71},"daily":{"temperature_2m_min":[null]}}"""
        );
        Assert.True(
            OpenMeteoWeather.Parse(weatherJson.RootElement, DateTimeOffset.Now).Low == null,
            "Missing forecast data remains unknown"
        );
    }

    [Fact]
    public void Weather_parser_does_not_manufacture_a_missing_temperature()
    {
        using var invalid = JsonDocument.Parse("{}");
        Assert.ThrowsAny<JsonException>(() =>
            OpenMeteoWeather.Parse(invalid.RootElement, DateTimeOffset.Now)
        );
    }
}
