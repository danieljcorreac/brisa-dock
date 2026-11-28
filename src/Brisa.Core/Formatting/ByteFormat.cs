using System.Globalization;

namespace Brisa.Core;

/// <summary>
/// Formats byte counts and byte rates with binary units (B, KB, MB, GB, TB). Values under 10 keep
/// one decimal; a value that would round to 1024 moves to the next unit, so "1024 KB" never
/// appears. Pass the display culture explicitly (the UI passes its Spanish culture for "1,5 GB").
/// </summary>
public static class ByteFormat
{
    static readonly string[] Units = ["B", "KB", "MB", "GB", "TB"];

    public static string Size(long bytes, CultureInfo? culture = null) =>
        Format(Math.Max(0, bytes), culture ?? CultureInfo.InvariantCulture);

    public static string Rate(double bytesPerSecond, CultureInfo? culture = null) =>
        Format(
            double.IsFinite(bytesPerSecond) ? Math.Max(0, bytesPerSecond) : 0,
            culture ?? CultureInfo.InvariantCulture
        ) + "/s";

    static string Format(double value, CultureInfo culture)
    {
        int unit = 0;
        while (unit < Units.Length - 1 && value >= 1024)
        {
            value /= 1024;
            unit++;
        }
        // Bytes are whole numbers; larger units keep one decimal below 10.
        bool decimals = unit > 0 && Math.Round(value, 1) < 10;
        double shown = Math.Round(value, decimals ? 1 : 0, MidpointRounding.AwayFromZero);
        if (shown >= 1024 && unit < Units.Length - 1)
        {
            unit++;
            shown = 1;
            decimals = true;
        }
        return shown.ToString(decimals ? "0.0" : "0", culture) + " " + Units[unit];
    }
}
