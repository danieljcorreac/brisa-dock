using System.Text.Json;

namespace Brisa.Core;

public static class UsageParser
{
    public static UsageSnapshot ClaudeDirect(JsonElement input, DateTimeOffset now)
    {
        List<QuotaWindow> windows = [];
        if (input.ValueKind == JsonValueKind.Object)
        {
            DateTimeOffset? Reset(JsonElement row)
            {
                if (
                    row.TryGetProperty("resets_at", out var at)
                    && at.ValueKind == JsonValueKind.String
                    && at.TryGetDateTimeOffset(out var date)
                )
                    return date;
                return Unix(row, "resets_at");
            }
            foreach (
                var (key, label, minutes) in new[]
                {
                    ("five_hour", QuotaWindows.Session, 300),
                    ("seven_day", QuotaWindows.Week, 10080),
                }
            )
                if (
                    input.TryGetProperty(key, out var row)
                    && row.ValueKind == JsonValueKind.Object
                    && Percentage(row, "utilization") is double p
                )
                    windows.Add(new(label, p, Reset(row), minutes));
            if (
                input.TryGetProperty("limits", out var limits)
                && limits.ValueKind == JsonValueKind.Array
            )
                foreach (var row in limits.EnumerateArray())
                {
                    if (
                        row.ValueKind != JsonValueKind.Object
                        || !row.TryGetProperty("kind", out var kind)
                        || kind.ValueKind != JsonValueKind.String
                        || Percentage(row, "percent") is not double p
                    )
                        continue;
                    string? label = kind.GetString() switch
                    {
                        "session" => QuotaWindows.Session,
                        "weekly_all" => QuotaWindows.Week,
                        _ => null,
                    };
                    if (
                        kind.GetString() == "weekly_scoped"
                        && row.TryGetProperty("scope", out var scope)
                        && scope.ValueKind == JsonValueKind.Object
                        && scope.TryGetProperty("model", out var model)
                        && model.ValueKind == JsonValueKind.Object
                        && model.TryGetProperty("display_name", out var name)
                        && name.ValueKind == JsonValueKind.String
                        && name.GetString()
                            ?.Contains(QuotaWindows.Fable, StringComparison.OrdinalIgnoreCase)
                            == true
                    )
                        label = QuotaWindows.Fable;
                    if (label != null && !windows.Any(w => w.Label == label))
                        windows.Add(
                            new(
                                label,
                                p,
                                Reset(row),
                                QuotaWindows.KindOf(label) == QuotaWindowKind.Session ? 300 : 10080
                            )
                        );
                }
        }
        return new UsageSnapshot(
            WidgetIds.Claude,
            windows.Count > 0 ? ConnectionState.Connected : ConnectionState.Unavailable,
            "",
            QuotaSources.ClaudeDesktopDirect,
            now,
            windows
                .OrderBy(w =>
                    QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Session ? 0
                    : QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Week ? 1
                    : 2
                )
                .ToArray()
        )
        {
            Notice =
                windows.Count > 0
                    ? UsageNotice.DesktopDirectQuotaAvailable
                    : UsageNotice.DesktopDirectQuotaUnavailable,
        }.WithFreshness(now);
    }

    static DateTimeOffset? Unix(JsonElement e, string name)
    {
        if (
            !e.TryGetProperty(name, out var value)
            || value.ValueKind != JsonValueKind.Number
            || !value.TryGetInt64(out var seconds)
        )
            return null;
        try
        {
            return DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    static double? Percentage(JsonElement e, string name)
    {
        if (
            !e.TryGetProperty(name, out var v)
            || v.ValueKind != JsonValueKind.Number
            || !v.TryGetDouble(out double p)
            || !double.IsFinite(p)
            || p < 0
            || p > 100
        )
            return null;
        return p;
    }

    public static UsageSnapshot Codex(JsonElement result, DateTimeOffset now)
    {
        if (result.ValueKind != JsonValueKind.Object)
            return new UsageSnapshot(
                WidgetIds.Chatgpt,
                ConnectionState.Unavailable,
                "",
                "Codex app-server",
                now,
                []
            )
            {
                Notice = UsageNotice.CodexResponseUnavailable,
            };
        JsonElement bucket = default;
        if (
            result.TryGetProperty("rateLimitsByLimitId", out var buckets)
            && buckets.ValueKind == JsonValueKind.Object
            && buckets.TryGetProperty("codex", out var codex)
        )
            bucket = codex;
        else if (
            result.TryGetProperty("rateLimits", out var single)
            && single.ValueKind == JsonValueKind.Object
        )
            bucket = single;
        if (bucket.ValueKind != JsonValueKind.Object)
            return new UsageSnapshot(
                WidgetIds.Chatgpt,
                ConnectionState.Unavailable,
                "",
                "Codex app-server",
                now,
                []
            )
            {
                Notice = UsageNotice.CodexPlanWithoutLimits,
            };
        List<QuotaWindow> windows = [];
        foreach (var key in new[] { "primary", "secondary" })
        {
            if (
                !bucket.TryGetProperty(key, out var w)
                || w.ValueKind != JsonValueKind.Object
                || Percentage(w, "usedPercent") is not double used
            )
                continue;
            int? minutes =
                w.TryGetProperty("windowDurationMins", out var duration)
                && duration.ValueKind == JsonValueKind.Number
                && duration.TryGetInt32(out int d)
                    ? d
                    : null;
            string label = minutes switch
            {
                >= 10080 => QuotaWindows.Week,
                >= 1440 => QuotaWindows.Day,
                >= 60 => $"{minutes / 60} h",
                > 0 => $"{minutes} min",
                _ => key == "primary" ? QuotaWindows.Session : QuotaWindows.Unnamed,
            };
            windows.Add(new(label, used, Unix(w, "resetsAt"), minutes));
        }
        return new UsageSnapshot(
            WidgetIds.Chatgpt,
            windows.Count > 0 ? ConnectionState.Connected : ConnectionState.Unavailable,
            "",
            "Codex app-server",
            now,
            windows
        )
        {
            Notice =
                windows.Count > 0
                    ? UsageNotice.CodexQuotaAvailable
                    : UsageNotice.CodexQuotaWithoutWindows,
        }.WithFreshness(now);
    }

    public static UsageSnapshot ClaudeStatusLine(JsonElement input, DateTimeOffset now)
    {
        List<QuotaWindow> windows = [];
        if (
            input.ValueKind == JsonValueKind.Object
            && input.TryGetProperty("rate_limits", out var limits)
            && limits.ValueKind == JsonValueKind.Object
        )
        {
            foreach (
                var (key, name, minutes) in new[]
                {
                    ("five_hour", QuotaWindows.Session, 300),
                    ("seven_day", QuotaWindows.Week, 10080),
                }
            )
                if (
                    limits.TryGetProperty(key, out var w)
                    && w.ValueKind == JsonValueKind.Object
                    && Percentage(w, "used_percentage") is double used
                )
                    windows.Add(new(name, used, Unix(w, "resets_at"), minutes));
            if (
                limits.TryGetProperty("model_scoped", out var models)
                && models.ValueKind == JsonValueKind.Array
            )
                foreach (var row in models.EnumerateArray())
                    if (
                        row.ValueKind == JsonValueKind.Object
                        && row.TryGetProperty("display_name", out var name)
                        && name.ValueKind == JsonValueKind.String
                        && name.GetString()
                            ?.Contains(QuotaWindows.Fable, StringComparison.OrdinalIgnoreCase)
                            == true
                        && Percentage(row, "used_percentage") is double p
                        && !windows.Any(w => QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Fable)
                    )
                        windows.Add(new(QuotaWindows.Fable, p, Unix(row, "resets_at"), 10080));
        }
        return new UsageSnapshot(
            WidgetIds.Claude,
            windows.Count > 0 ? ConnectionState.Connected : ConnectionState.Unavailable,
            "",
            QuotaSources.ClaudeCodeStatusLine,
            now,
            windows
        )
        {
            Notice =
                windows.Count > 0
                    ? UsageNotice.CodeQuotaAvailable
                    : UsageNotice.CodeQuotaUnavailable,
        }.WithFreshness(now);
    }
}
