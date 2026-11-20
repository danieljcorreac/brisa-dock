using System.Text.Json;

namespace Brisa.Core;

/// <summary>Reads only Desktop's quota history; never opens session stores or credentials.</summary>
public sealed class ClaudeDesktopProvider(string? historyPath = null, TimeProvider? clock = null)
    : IUsageProvider
{
    public const int MaxBytes = 4 * 1024 * 1024;
    public string Id => WidgetIds.Claude;
    public static string DefaultPath =>
        Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "Claude",
            "plan-usage-history.json"
        );

    public async Task<UsageSnapshot> RefreshAsync(CancellationToken cancellationToken)
    {
        try
        {
            string path = historyPath ?? DefaultPath;
            if (!File.Exists(path))
                return Empty(UsageNotice.DesktopHistoryMissing);
            await using var input = new FileStream(
                path,
                FileMode.Open,
                FileAccess.Read,
                FileShare.ReadWrite | FileShare.Delete,
                4096,
                true
            );
            if (input.Length > MaxBytes)
                return Empty(UsageNotice.DesktopHistoryTooLarge);
            using var output = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (output.Length + read > MaxBytes)
                    return Empty(UsageNotice.DesktopHistoryTooLarge);
                output.Write(buffer, 0, read);
            }
            using var doc = JsonDocument.Parse(output.ToArray());
            return Parse(doc.RootElement, (clock ?? TimeProvider.System).GetLocalNow());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            return new(
                WidgetIds.Claude,
                ConnectionState.Error,
                "",
                "Claude Desktop · historial local",
                null,
                []
            )
            {
                Notice = UsageNotice.DesktopHistoryUnreadable,
            };
        }
    }

    static UsageSnapshot Empty(UsageNotice notice) =>
        new(
            WidgetIds.Claude,
            ConnectionState.Unavailable,
            "",
            "Claude Desktop · historial local",
            null,
            []
        )
        {
            Notice = notice,
        };

    public static UsageSnapshot Parse(JsonElement root, DateTimeOffset now)
    {
        if (
            root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("version", out var version)
            || version.ValueKind != JsonValueKind.Number
            || !version.TryGetInt32(out int v)
            || v != 2
            || !root.TryGetProperty("samples", out var samples)
            || samples.ValueKind != JsonValueKind.Array
        )
            return Empty(UsageNotice.DesktopHistoryUnsupported);
        if (samples.GetArrayLength() > 20000)
            return Empty(UsageNotice.DesktopHistoryTooManySamples);
        string? organization = null;
        JsonElement latest = default;
        DateTimeOffset? latestAt = null;
        foreach (var sample in samples.EnumerateArray())
        {
            if (
                sample.ValueKind != JsonValueKind.Object
                || !sample.TryGetProperty("org", out var org)
                || org.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(org.GetString())
            )
                continue;
            string identity = org.GetString()!;
            if (organization != null && organization != identity)
                return Empty(UsageNotice.DesktopHistoryMultipleAccounts);
            organization = identity;
            if (
                !sample.TryGetProperty("t", out var time)
                || time.ValueKind != JsonValueKind.Number
                || !time.TryGetInt64(out long ms)
            )
                continue;
            DateTimeOffset at;
            try
            {
                at = DateTimeOffset.FromUnixTimeMilliseconds(ms);
            }
            catch (ArgumentOutOfRangeException)
            {
                continue;
            }
            if (at > now.AddMinutes(2) || (latestAt.HasValue && at <= latestAt.Value))
                continue;
            latestAt = at;
            latest = sample;
        }
        if (
            latestAt == null
            || !latest.TryGetProperty("u", out var usage)
            || usage.ValueKind != JsonValueKind.Object
        )
            return Empty(UsageNotice.DesktopHistoryNoReading);
        List<QuotaWindow> windows = [];
        foreach (
            var (key, label, minutes) in new[]
            {
                ("fh", QuotaWindows.Session, 300),
                ("sd", QuotaWindows.Week, 10080),
            }
        )
            if (
                usage.TryGetProperty(key, out var value)
                && value.ValueKind == JsonValueKind.Number
                && value.TryGetDouble(out double p)
                && double.IsFinite(p)
                && p is >= 0 and <= 100
            )
                windows.Add(new(label, p, null, minutes));
        return new UsageSnapshot(
            WidgetIds.Claude,
            windows.Count > 0 ? ConnectionState.Connected : ConnectionState.Unavailable,
            "",
            "Claude Desktop · historial local",
            latestAt,
            windows
        )
        {
            Notice =
                windows.Count > 0
                    ? UsageNotice.DesktopHistoryAvailable
                    : UsageNotice.DesktopHistoryNoPercentages,
        }.WithFreshness(now);
    }
}
