namespace Brisa.Core;

/// <summary>What a quota tile or panel can honestly show for a snapshot at a given time.</summary>
public enum QuotaDisplayState
{
    /// <summary>A current reading: percentages are drawn as they are.</summary>
    Current,

    /// <summary>A reading that is no longer current: shown muted and labelled as previous.</summary>
    Previous,

    /// <summary>A query is running and there is no reading to show yet.</summary>
    Loading,

    /// <summary>The source failed and there is no reading to show.</summary>
    Error,

    /// <summary>The source answered without percentages.</summary>
    Unavailable,

    /// <summary>No source is connected or nothing has been read yet.</summary>
    Disconnected,
}

/// <summary>How close a quota window is to its limit, for the meter's color.</summary>
public enum QuotaLevel
{
    /// <summary>Below <see cref="QuotaDisplay.ElevatedPercent"/>: plenty left.</summary>
    Low,

    /// <summary>From <see cref="QuotaDisplay.ElevatedPercent"/> to below the near-limit mark.</summary>
    Medium,

    /// <summary>From <see cref="QuotaDisplay.NearLimitPercent"/> on: close to or at the limit.</summary>
    High,
}

/// <summary>Which local day a reset falls on, relative to now.</summary>
public enum ResetDay
{
    Today,
    Tomorrow,
    Later,
}

/// <summary>
/// Time left until a quota window resets, rounded up to whole minutes, and the local instant
/// (in the offset of "now") at which it happens.
/// </summary>
public readonly record struct ResetCountdown(
    int Days,
    int Hours,
    int Minutes,
    ResetDay Day,
    DateTimeOffset At
);

public static class QuotaDisplay
{
    /// <summary>From this percentage on, a window is drawn as close to its limit.</summary>
    public const double NearLimitPercent = 85;

    /// <summary>Age after which a reading is no longer current (matches WithFreshness).</summary>
    public static readonly TimeSpan MaximumAge = TimeSpan.FromMinutes(15);

    public static bool NearLimit(double percent) => percent >= NearLimitPercent;

    /// <summary>From this percentage on, a window is drawn as elevated (amber).</summary>
    public const double ElevatedPercent = 60;

    /// <summary>
    /// Color level of a window's meter: green below 60 %, amber from 60 % and red from the
    /// near-limit mark (85 %), where the "casi al límite" warning starts too. An unreadable
    /// percentage reads as low; the meter is not drawn for it anyway.
    /// </summary>
    public static QuotaLevel Level(double percent) =>
        !double.IsFinite(percent) ? QuotaLevel.Low
        : NearLimit(percent) ? QuotaLevel.High
        : percent >= ElevatedPercent ? QuotaLevel.Medium
        : QuotaLevel.Low;

    /// <summary>
    /// Display state of <paramref name="snapshot"/> at <paramref name="now"/>. A query in
    /// progress keeps the previous percentages on screen; when those percentages are older than
    /// <see cref="MaximumAge"/> or a window has already reset, they are a previous reading, never
    /// a current one.
    /// </summary>
    public static QuotaDisplayState StateOf(UsageSnapshot snapshot, DateTimeOffset now)
    {
        var current = snapshot.WithFreshness(now);
        if (current.Windows.Count > 0)
            return
                current.IsPreviousReading
                || current.State == ConnectionState.Loading && Outdated(current, now)
                ? QuotaDisplayState.Previous
                : QuotaDisplayState.Current;
        return current.State switch
        {
            ConnectionState.Loading => QuotaDisplayState.Loading,
            ConnectionState.Error => QuotaDisplayState.Error,
            ConnectionState.Disconnected => QuotaDisplayState.Disconnected,
            _ => QuotaDisplayState.Unavailable,
        };
    }

    static bool Outdated(UsageSnapshot snapshot, DateTimeOffset now) =>
        snapshot.UpdatedAt is not { } updated
        || now - updated > MaximumAge
        || snapshot.Windows.Any(w => w.Expired(now));

    /// <summary>
    /// The next instant at which what a view shows for <paramref name="snapshot"/> can change
    /// without a new snapshot: the next minute (ages and countdowns), the moment the reading
    /// stops being current, or a window reset. Views redraw only from then on.
    /// </summary>
    public static DateTimeOffset NextChange(UsageSnapshot snapshot, DateTimeOffset now)
    {
        var next = new DateTimeOffset(
            now.Ticks - now.Ticks % TimeSpan.TicksPerMinute,
            now.Offset
        ).AddMinutes(1);
        // WithFreshness marks a reading old only once its age exceeds the maximum.
        if (
            snapshot.UpdatedAt is { } updated
            && (updated + MaximumAge).AddTicks(1) is var aged
            && aged > now
        )
            next = aged < next ? aged : next;
        foreach (var window in snapshot.Windows)
            if (window.ResetsAt is { } reset && reset > now && reset < next)
                next = reset;
        return next;
    }

    /// <summary>Whole minutes since the reading, or null when the reading time is unknown.</summary>
    public static int? AgeMinutes(UsageSnapshot snapshot, DateTimeOffset now) =>
        snapshot.UpdatedAt is { } updated && updated <= now
            ? (int)Math.Min(int.MaxValue, Math.Floor((now - updated).TotalMinutes))
            : null;

    /// <summary>
    /// Countdown to the window's displayed reset, or null when the provider gave no reset or
    /// the window has already reset.
    /// </summary>
    public static ResetCountdown? Countdown(QuotaWindow window, DateTimeOffset now)
    {
        if (window.DisplayReset is not { } reset || window.Expired(now) || reset <= now)
            return null;
        long minutes = Math.Max(1, (long)Math.Ceiling((reset - now).TotalMinutes));
        var local = reset.ToOffset(now.Offset);
        int days = (local.Date - now.Date).Days;
        return new(
            (int)Math.Min(int.MaxValue, minutes / 1440),
            (int)(minutes % 1440 / 60),
            (int)(minutes % 60),
            days <= 0 ? ResetDay.Today
                : days == 1 ? ResetDay.Tomorrow
                : ResetDay.Later,
            local
        );
    }

    /// <summary>The earliest upcoming reset among <paramref name="windows"/>.</summary>
    public static (QuotaWindow Window, ResetCountdown Countdown)? NextReset(
        IEnumerable<QuotaWindow> windows,
        DateTimeOffset now
    )
    {
        (QuotaWindow, ResetCountdown)? next = null;
        foreach (var window in windows)
            if (
                Countdown(window, now) is { } countdown
                && (next is not { } best || countdown.At < best.Item2.At)
            )
                next = (window, countdown);
        return next;
    }

    /// <summary>Number of columns in the aggregate quota tile: 5 h, Semana and Fable.</summary>
    public const int AggregateColumnCount = 3;

    /// <summary>
    /// Places windows in the aggregate columns (5 h, Semana, Fable). A window of another kind
    /// (a Codex day or two-hour window, say) keeps its position from the provider in the first
    /// two columns when that column is free, so it is shown instead of dropped. Fable is only
    /// ever shown in its own column.
    /// </summary>
    public static IReadOnlyList<QuotaWindow?> AggregateColumns(IReadOnlyList<QuotaWindow> windows)
    {
        var columns = new QuotaWindow?[AggregateColumnCount];
        var unmatched = new List<(int Index, QuotaWindow Window)>();
        for (int i = 0; i < windows.Count; i++)
        {
            int column = QuotaWindows.DisplayKind(windows[i]) switch
            {
                QuotaWindowKind.Session => 0,
                QuotaWindowKind.Week => 1,
                QuotaWindowKind.Fable => 2,
                _ => -1,
            };
            if (column < 0)
                unmatched.Add((i, windows[i]));
            else
                columns[column] ??= windows[i];
        }
        foreach (var (index, window) in unmatched)
        {
            int column =
                index < 2 && columns[index] == null ? index
                : columns[0] == null ? 0
                : columns[1] == null ? 1
                : -1;
            if (column >= 0)
                columns[column] = window;
        }
        return columns;
    }
}
