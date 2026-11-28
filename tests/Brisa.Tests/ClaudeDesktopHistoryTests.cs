using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClaudeDesktopHistoryTests
{
    static readonly DateTimeOffset DesktopNow = DateTimeOffset.FromUnixTimeMilliseconds(
        1794823200000
    );

    sealed record DesktopSample(long t, string org, object u);

    static DesktopSample CurrentDesktopSample() =>
        new(
            DesktopNow.AddMinutes(-2).ToUnixTimeMilliseconds(),
            "fixture-org",
            new { fh = 0, sd = 60 }
        );

    static UsageSnapshot DesktopParse(object[] samples, object? version = null)
    {
        using var json = JsonDocument.Parse(
            JsonSerializer.Serialize(new { version = version ?? (object)2, samples })
        );
        return ClaudeDesktopProvider.Parse(json.RootElement, DesktopNow);
    }

    [Fact]
    public void Real_zero_is_read_and_resets_are_not_invented()
    {
        var desktopReading = DesktopParse([CurrentDesktopSample()]);
        Assert.True(
            desktopReading.State == ConnectionState.Connected
                && desktopReading.Windows.Count == 2
                && desktopReading.Windows[0].UsedPercent == 0
                && desktopReading.Windows[1].UsedPercent == 60
                && desktopReading.Windows.All(w => w.ResetsAt == null),
            "Desktop quota reads real zero and weekly percentages without inventing reset dates"
        );
    }

    [Fact]
    public void Old_samples_remain_visibly_stale()
    {
        var oldDesktop = CurrentDesktopSample() with
        {
            t = DesktopNow.AddMinutes(-16).ToUnixTimeMilliseconds(),
        };
        Assert.True(
            DesktopParse([oldDesktop]).State == ConnectionState.Stale,
            "Old Desktop quota remains visibly stale instead of becoming a fresh reading"
        );
    }

    [Fact]
    public void The_latest_sample_is_selected_by_timestamp_rather_than_file_order()
    {
        var desktopSample = CurrentDesktopSample();
        var oldDesktop = desktopSample with
        {
            t = DesktopNow.AddMinutes(-16).ToUnixTimeMilliseconds(),
        };
        Assert.True(
            DesktopParse([desktopSample, oldDesktop]).UpdatedAt
                == DesktopParse([desktopSample]).UpdatedAt,
            "Desktop selects the latest sample by timestamp rather than file order"
        );
    }

    [Fact]
    public void Multiple_organizations_are_rejected_as_ambiguous()
    {
        var desktopSample = CurrentDesktopSample();
        Assert.True(
            DesktopParse([desktopSample, desktopSample with { org = "other-org" }]).State
                == ConnectionState.Unavailable,
            "Desktop refuses ambiguous histories from multiple organizations"
        );
    }

    [Theory]
    [InlineData("2")]
    [InlineData(3)]
    public void Unsupported_versions_are_rejected(object version) =>
        Assert.Equal(
            ConnectionState.Unavailable,
            DesktopParse([CurrentDesktopSample()], version).State
        );

    [Fact]
    public void Percentages_outside_the_valid_range_are_rejected()
    {
        Assert.True(
            DesktopParse([
                CurrentDesktopSample() with
                {
                    u = new { fh = -1, sd = 101 },
                },
            ]).Windows.Count == 0,
            "Desktop rejects percentages outside the valid range"
        );
    }

    [Fact]
    public void Missing_windows_remain_missing_rather_than_zero()
    {
        Assert.True(
            DesktopParse([CurrentDesktopSample() with { u = new { sd = 42 } }]).Windows.Count == 1
                && DesktopParse([]).Windows.Count == 0,
            "Missing Desktop windows remain missing rather than appearing as zero"
        );
    }

    [Fact]
    public void Implausible_future_samples_are_ignored()
    {
        Assert.True(
            DesktopParse([
                CurrentDesktopSample() with
                {
                    t = DesktopNow.AddHours(1).ToUnixTimeMilliseconds(),
                },
            ]).Windows.Count == 0,
            "Desktop ignores implausible future timestamps"
        );
    }

    [Fact]
    public void Repeated_polls_retain_source_without_duplicating_unchanged_samples()
    {
        var desktopReading = DesktopParse([CurrentDesktopSample()]);
        var sourceHistory = new List<QuotaSample>();
        UsageHistory.Append(sourceHistory, desktopReading, DesktopNow);
        UsageHistory.Append(sourceHistory, desktopReading, DesktopNow.AddMinutes(1));
        Assert.True(
            sourceHistory.Count == 2 && sourceHistory.All(s => s.Source == desktopReading.Source),
            "Repeated Desktop polls retain source attribution without duplicating unchanged samples"
        );
    }

    [Fact]
    public void Quota_trends_keep_claude_sources_separate()
    {
        var sourceTrend = UsageHistory.Trend(
            [
                new("claude", "Sesión", 20, DesktopNow, null, "Code"),
                new("claude", "Sesión", 21, DesktopNow.AddMinutes(1), null, "Desktop"),
            ],
            "claude",
            "Sesión"
        );
        Assert.True(
            sourceTrend.Count == 2,
            "Quota graphs separate samples from different Claude sources"
        );
    }

    [Fact]
    public void Restoring_a_backup_does_not_grant_desktop_session_access()
    {
        var preservedConsent = new DockSettings { ClaudeDesktopDirect = false };
        SettingsBackup.Apply(preservedConsent, new DockSettings { ClaudeDesktopDirect = true });
        Assert.True(
            !preservedConsent.ClaudeDesktopDirect,
            "Portable backup restoration cannot silently grant Desktop session access"
        );
    }

    [Fact]
    public void Claude_source_selection_survives_a_settings_roundtrip()
    {
        var sourceSettings = new DockSettings { ClaudeSource = ClaudeSource.Desktop };
        sourceSettings.Normalize();
        Assert.True(
            JsonSerializer
                .Deserialize<DockSettings>(JsonSerializer.Serialize(sourceSettings))!
                .ClaudeSource == ClaudeSource.Desktop,
            "Claude source selection survives settings roundtrip"
        );
    }

    [Fact]
    public void Unknown_claude_sources_fall_back_to_the_code_connector()
    {
        var sourceSettings = JsonSerializer.Deserialize<DockSettings>(
            "{\"ClaudeSource\":\"unknown\"}"
        )!;
        sourceSettings.Normalize();
        Assert.True(
            sourceSettings.ClaudeSource == ClaudeSource.Code,
            "Unknown Claude sources fall back to the existing Code connector"
        );
    }

    [Fact]
    public void Restoring_a_backup_cannot_silently_enable_the_desktop_quota_reader()
    {
        var restoreConnection = new DockSettings { ClaudeSource = ClaudeSource.Off };
        SettingsBackup.Apply(
            restoreConnection,
            new DockSettings { ClaudeSource = ClaudeSource.Desktop }
        );
        Assert.True(
            restoreConnection.ClaudeSource == ClaudeSource.Off,
            "Restoring a backup cannot silently enable the Desktop quota reader"
        );
    }
}
