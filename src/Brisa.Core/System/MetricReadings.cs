namespace Brisa.Core;

/// <summary>Average of the last few samples; empty until the first valid sample.</summary>
public sealed class MovingAverage(int size = 3)
{
    readonly Queue<double> samples = new();

    public double? Value => samples.Count == 0 ? null : samples.Average();

    public void Add(double sample)
    {
        if (!double.IsFinite(sample))
            return;
        samples.Enqueue(sample);
        while (samples.Count > size)
            samples.Dequeue();
    }

    public void Clear() => samples.Clear();
}

public enum BatteryState
{
    /// <summary>Windows did not answer the power status query.</summary>
    Unreadable,

    /// <summary>The power status was read and there is no battery (a desktop).</summary>
    NoBattery,

    /// <summary>A battery percentage is available.</summary>
    Level,
}

public static class MetricLevels
{
    /// <summary>CPU and memory use at or above this percentage use the warning ink.</summary>
    public const double HighUse = 90;

    /// <summary>A battery below this percentage uses the low ink.</summary>
    public const int BatteryLow = 20;

    /// <summary>A drive with less than this percentage free uses the warning ink.</summary>
    public const double LowFreeSpace = 10;

    public static bool IsHighUse(double? percent) => percent >= HighUse;

    public static bool IsBatteryLow(byte? percent) => percent < BatteryLow;

    public static BatteryState Battery(bool statusRead, byte? percent) =>
        !statusRead ? BatteryState.Unreadable
        : percent.HasValue ? BatteryState.Level
        : BatteryState.NoBattery;

    /// <summary>Used share of a drive, 0-100; 0 for an empty or invalid total.</summary>
    public static double UsedPercent(long total, long free) =>
        total <= 0 ? 0 : Math.Clamp((total - Math.Clamp(free, 0, total)) * 100d / total, 0, 100);

    public static bool IsLowOnSpace(long total, long free) =>
        total > 0 && 100 - UsedPercent(total, free) < LowFreeSpace;
}
