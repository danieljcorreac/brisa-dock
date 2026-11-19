using System.Text;
using System.Text.Json;
using Brisa.Bridge;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class BridgeCacheTests
{
    [Theory]
    [InlineData(
        """{"rate_limits":{"five_hour":{"used_percentage":12.5,"resets_at":1700000000},"seven_day":{"used_percentage":34},"model_scoped":[{"display_name":"Fable","used_percentage":75,"resets_at":1700000001}]}}""",
        """{"capturedAt":"2025-01-02T03:04:05+00:00","rate_limits":{"five_hour":{"used_percentage":12.5,"resets_at":1700000000},"seven_day":{"used_percentage":34,"resets_at":null},"model_scoped":[{"display_name":"Fable","used_percentage":75,"resets_at":1700000001}]}}"""
    )]
    [InlineData(
        """{}""",
        """{"capturedAt":"2025-01-02T03:04:05+00:00","rate_limits":{"five_hour":null,"seven_day":null,"model_scoped":[]}}"""
    )]
    public void The_cache_keeps_the_legacy_UTF8_payload(string input, string expected)
    {
        using var document = JsonDocument.Parse(input);
        var now = new DateTimeOffset(2025, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var snapshot = UsageParser.ClaudeStatusLine(document.RootElement, now);
        Assert.Equal(
            Encoding.UTF8.GetBytes(expected),
            Encoding.UTF8.GetBytes(BridgeCache.Serialize(snapshot, now))
        );
    }
}
