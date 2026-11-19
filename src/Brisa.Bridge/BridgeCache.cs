using System.Text.Json;
using Brisa.Core;

namespace Brisa.Bridge;

internal static class BridgeCache
{
    public static string Serialize(UsageSnapshot snapshot, DateTimeOffset now)
    {
        var five = snapshot.Windows.FirstOrDefault(w =>
            QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Session
        );
        var seven = snapshot.Windows.FirstOrDefault(w =>
            QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Week
        );
        return JsonSerializer.Serialize(
            new
            {
                capturedAt = now,
                rate_limits = new
                {
                    five_hour = five == null
                        ? null
                        : new
                        {
                            used_percentage = five.UsedPercent,
                            resets_at = five.ResetsAt?.ToUnixTimeSeconds(),
                        },
                    seven_day = seven == null
                        ? null
                        : new
                        {
                            used_percentage = seven.UsedPercent,
                            resets_at = seven.ResetsAt?.ToUnixTimeSeconds(),
                        },
                    model_scoped = snapshot
                        .Windows.Where(w => QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Fable)
                        .Select(w => new
                        {
                            display_name = w.Label,
                            used_percentage = w.UsedPercent,
                            resets_at = w.ResetsAt?.ToUnixTimeSeconds(),
                        })
                        .ToArray(),
                },
            }
        );
    }
}
