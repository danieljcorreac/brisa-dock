using System.Text.Json;
using Brisa.Core;

namespace Brisa.Tests;

/// <summary>Deterministic quota payloads and credentials shared by the usage test classes.</summary>
internal static class UsageFixtures
{
    public static string DirectQuotaPayload(DateTimeOffset now) =>
        JsonSerializer.Serialize(
            new
            {
                five_hour = new { utilization = 2, resets_at = now.AddHours(5) },
                seven_day = new { utilization = 67, resets_at = now.AddDays(7) },
                limits = new[]
                {
                    new
                    {
                        kind = "weekly_scoped",
                        percent = 26,
                        resets_at = now.AddDays(7),
                        scope = new { model = new { id = (string?)null, display_name = "Fable" } },
                    },
                },
            }
        );

    public static ClaudeDesktopCredential DirectCredential() =>
        new("fixture-secret", "account:org");
}
