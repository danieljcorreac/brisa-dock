using System.Text.Json;
using System.Text.Json.Serialization;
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
        var models = snapshot
            .Windows.Where(w => QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Fable)
            .Select(w => new BridgeModel(w.Label, w.UsedPercent, w.ResetsAt?.ToUnixTimeSeconds()))
            .ToArray();
        return JsonSerializer.Serialize(
            new BridgePayload(now, new(Window(five), Window(seven), models)),
            BridgeCacheJson.Default.BridgePayload
        );
    }

    static BridgeWindow? Window(QuotaWindow? window) =>
        window == null ? null : new(window.UsedPercent, window.ResetsAt?.ToUnixTimeSeconds());
}

internal sealed record BridgePayload(
    [property: JsonPropertyName("capturedAt")] DateTimeOffset CapturedAt,
    [property: JsonPropertyName("rate_limits")] BridgeLimits RateLimits
);

internal sealed record BridgeLimits(
    [property: JsonPropertyName("five_hour")] BridgeWindow? FiveHour,
    [property: JsonPropertyName("seven_day")] BridgeWindow? SevenDay,
    [property: JsonPropertyName("model_scoped")] BridgeModel[] Models
);

internal sealed record BridgeWindow(
    [property: JsonPropertyName("used_percentage")] double UsedPercent,
    [property: JsonPropertyName("resets_at")] long? ResetsAt
);

internal sealed record BridgeModel(
    [property: JsonPropertyName("display_name")] string Name,
    [property: JsonPropertyName("used_percentage")] double UsedPercent,
    [property: JsonPropertyName("resets_at")] long? ResetsAt
);

[JsonSerializable(typeof(BridgePayload))]
internal sealed partial class BridgeCacheJson : JsonSerializerContext;
