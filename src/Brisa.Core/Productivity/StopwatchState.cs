namespace Brisa.Core;

/// <summary>One recorded lap: its own duration (split) and the running total when it ended.</summary>
public readonly record struct LapRow(
    int Number,
    TimeSpan Split,
    TimeSpan Total,
    bool Fastest,
    bool Slowest
);

/// <summary>
/// The stopwatch on the injected clock's monotonic timestamps, so wall-clock changes do not
/// move it. A reset can be undone until the stopwatch starts again.
/// </summary>
public sealed class StopwatchState(TimeProvider clock)
{
    public const int MaxLaps = 99;

    TimeSpan accumulated;
    long? startedAt;
    readonly List<TimeSpan> laps = [];
    (TimeSpan Elapsed, TimeSpan[] Laps)? resetUndo;

    public bool Running => startedAt.HasValue;

    public TimeSpan Elapsed =>
        accumulated + (startedAt is long start ? clock.GetElapsedTime(start) : TimeSpan.Zero);

    /// <summary>Running totals at each lap, oldest first.</summary>
    public IReadOnlyList<TimeSpan> LapTotals => laps;

    public bool IsZero => !Running && accumulated == TimeSpan.Zero && laps.Count == 0;

    public bool CanUndoReset => resetUndo != null;

    public bool CanLap => Running && laps.Count < MaxLaps;

    public void Start()
    {
        if (Running)
            return;
        startedAt = clock.GetTimestamp();
        resetUndo = null;
    }

    public void Pause()
    {
        if (!Running)
            return;
        accumulated = Elapsed;
        startedAt = null;
    }

    /// <summary>Records a lap while running, up to <see cref="MaxLaps"/>.</summary>
    public bool Lap()
    {
        if (!CanLap)
            return false;
        laps.Add(Elapsed);
        return true;
    }

    /// <summary>Stops and clears the time and laps, keeping them for <see cref="UndoReset"/>.</summary>
    public void Reset()
    {
        if (IsZero)
            return;
        resetUndo = (Elapsed, laps.ToArray());
        accumulated = TimeSpan.Zero;
        startedAt = null;
        laps.Clear();
    }

    public bool UndoReset()
    {
        if (resetUndo is not { } saved || !IsZero)
            return false;
        accumulated = saved.Elapsed;
        laps.AddRange(saved.Laps);
        resetUndo = null;
        return true;
    }

    /// <summary>
    /// Lap rows, newest first, with the fastest and slowest splits marked once there are at
    /// least three laps (with two, "fastest" and "slowest" say nothing new).
    /// </summary>
    public static LapRow[] Rows(IReadOnlyList<TimeSpan> totals)
    {
        var splits = new TimeSpan[totals.Count];
        for (int i = 0; i < totals.Count; i++)
            splits[i] = totals[i] - (i == 0 ? TimeSpan.Zero : totals[i - 1]);
        bool marked = splits.Length >= 3 && splits.Distinct().Count() > 1;
        var fastest = marked ? splits.Min() : TimeSpan.MinValue;
        var slowest = marked ? splits.Max() : TimeSpan.MaxValue;
        var rows = new LapRow[totals.Count];
        for (int i = 0; i < totals.Count; i++)
            rows[totals.Count - 1 - i] = new(
                i + 1,
                splits[i],
                totals[i],
                splits[i] == fastest,
                splits[i] == slowest
            );
        return rows;
    }
}
