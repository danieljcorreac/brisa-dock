using System.Globalization;
using System.Text.RegularExpressions;

namespace Brisa.Core;

public static partial class MediaText
{
    [GeneratedRegex("^[0-9A-Fa-f]{12,}$")]
    private static partial Regex OpaqueId();

    /// <summary>
    /// A readable application name from a media session's AppUserModelID: drops the "!App"
    /// entry, the package hash, ".exe" and a "Publisher." prefix, and capitalizes the first
    /// letter. Returns "" when the id carries no readable name (an opaque hash).
    /// </summary>
    public static string SourceLabel(string? appUserModelId)
    {
        if (string.IsNullOrWhiteSpace(appUserModelId))
            return "";
        string value = appUserModelId.Trim();
        value = value.Split('!')[0];
        value = value.Replace('/', '\\').Split('\\')[^1];
        value = value.Split('_')[0];
        if (value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            value = value[..^4];
        int dot = value.LastIndexOf('.');
        if (dot > 0 && dot < value.Length - 1)
            value = value[(dot + 1)..];
        value = value.Trim();
        if (value.Length == 0 || OpaqueId().IsMatch(value))
            return "";
        return char.ToUpper(value[0], CultureInfo.InvariantCulture) + value[1..];
    }

    /// <summary>
    /// Clock text for a playback position: "m:ss" under an hour, "h:mm:ss" from one hour.
    /// Negative and invalid values show as zero.
    /// </summary>
    public static string Duration(TimeSpan value)
    {
        if (value < TimeSpan.Zero)
            value = TimeSpan.Zero;
        return value.TotalHours >= 1
            ? string.Create(
                CultureInfo.InvariantCulture,
                $"{(int)value.TotalHours}:{value.Minutes:00}:{value.Seconds:00}"
            )
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{(int)value.TotalMinutes}:{value.Seconds:00}"
            );
    }

    public static string Duration(double seconds) =>
        Duration(
            double.IsFinite(seconds) && seconds < TimeSpan.MaxValue.TotalSeconds
                ? TimeSpan.FromSeconds(seconds)
                : TimeSpan.Zero
        );
}
