namespace Brisa.Core;

public readonly record struct DockVisibilityContext(
    bool AutoHide,
    bool HideFullscreen,
    bool Fullscreen,
    bool PointerAtEdge,
    bool PointerOverDock,
    bool PanelOpen,
    bool KeepOnDesktop,
    bool DesktopActive,
    bool HoldOpen
);

public static class DockVisibilityPolicy
{
    public static bool ShouldReveal(DockVisibilityContext c)
    {
        if (c.HideFullscreen && c.Fullscreen)
            return false;
        if (!c.AutoHide)
            return true;
        return c.PointerAtEdge
            || c.PointerOverDock
            || c.PanelOpen
            || c.HoldOpen
            || (c.KeepOnDesktop && c.DesktopActive);
    }
}

public static class CalendarProgress
{
    public static DateTime GridStart(DateTime month)
    {
        var first = new DateTime(month.Year, month.Month, 1);
        return first.AddDays(-(((int)first.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7));
    }

    public static double Day(DateTime now) =>
        now.TimeOfDay.TotalSeconds / TimeSpan.FromDays(1).TotalSeconds * 100;

    public static double Month(DateTime now) =>
        (now.Day - 1 + now.TimeOfDay.TotalDays) / DateTime.DaysInMonth(now.Year, now.Month) * 100;

    public static double Year(DateTime now) =>
        (now - new DateTime(now.Year, 1, 1)).TotalSeconds
        / (End(ProgressPeriod.Year, now) - new DateTime(now.Year, 1, 1)).TotalSeconds
        * 100;

    // Progress follows the wall clock of the local date and time it is given: on a day with a
    // daylight-saving change, noon reads 50 % and the time left is counted to wall midnight.

    public static double Percent(ProgressPeriod period, DateTime now) =>
        period switch
        {
            ProgressPeriod.Day => Day(now),
            ProgressPeriod.Month => Month(now),
            _ => Year(now),
        };

    /// <summary>Decimals the dock tile shows: one for the day and month, none for the year.</summary>
    public static int Decimals(ProgressPeriod period) => period == ProgressPeriod.Year ? 0 : 1;

    /// <summary>
    /// The percentage rounded to what the tile shows, so ticks that do not change the visible
    /// text do not move (or animate) the bar either.
    /// </summary>
    public static double Displayed(ProgressPeriod period, DateTime now) =>
        Math.Round(
            Math.Clamp(Percent(period, now), 0, 100),
            Decimals(period),
            MidpointRounding.AwayFromZero
        );

    /// <summary>Wall-clock start of the next day, month or year.</summary>
    public static DateTime End(ProgressPeriod period, DateTime now) =>
        period switch
        {
            ProgressPeriod.Day => now.Date == DateTime.MaxValue.Date
                ? DateTime.MaxValue
                : now.Date.AddDays(1),
            ProgressPeriod.Month => now.Year == 9999 && now.Month == 12
                ? DateTime.MaxValue
                : new DateTime(now.Year, now.Month, 1).AddMonths(1),
            _ => now.Year == 9999 ? DateTime.MaxValue : new DateTime(now.Year + 1, 1, 1),
        };

    public static TimeSpan Remaining(ProgressPeriod period, DateTime now) => End(period, now) - now;

    /// <summary>
    /// The time left in its largest whole unit, for a compact caption: days from one day on,
    /// hours from one hour on, otherwise minutes rounded up (so the last seconds read 1 min).
    /// </summary>
    public static (int Amount, ProgressUnit Unit) Coarse(TimeSpan remaining) =>
        remaining >= TimeSpan.FromDays(1) ? ((int)remaining.TotalDays, ProgressUnit.Day)
        : remaining >= TimeSpan.FromHours(1) ? ((int)remaining.TotalHours, ProgressUnit.Hour)
        : ((int)Math.Ceiling(Math.Max(0, remaining.TotalMinutes)), ProgressUnit.Minute);
}

public enum ProgressPeriod
{
    Day,
    Month,
    Year,
}

public enum ProgressUnit
{
    Day,
    Hour,
    Minute,
}

public sealed class Countdown
{
    TimeSpan remaining = TimeSpan.FromMinutes(5);
    DateTimeOffset? deadline;
    public bool Running => deadline.HasValue;

    public TimeSpan Remaining(DateTimeOffset now) =>
        deadline.HasValue
            ? (deadline.Value > now ? deadline.Value - now : TimeSpan.Zero)
            : remaining;

    /// <summary>
    /// The remaining time as a countdown shows it: whole seconds rounded up, so the display
    /// reaches zero only when the countdown is due instead of a second early.
    /// </summary>
    public static TimeSpan Displayed(TimeSpan remaining) =>
        remaining <= TimeSpan.Zero
            ? TimeSpan.Zero
            : TimeSpan.FromSeconds(Math.Ceiling(remaining.TotalSeconds));

    public void Set(TimeSpan value)
    {
        remaining = value < TimeSpan.Zero ? TimeSpan.Zero : value;
        deadline = null;
    }

    public void Start(DateTimeOffset now)
    {
        if (!Running && remaining > TimeSpan.Zero)
            deadline = now + remaining;
    }

    public void Pause(DateTimeOffset now)
    {
        remaining = Remaining(now);
        deadline = null;
    }

    public bool CompleteIfDue(DateTimeOffset now)
    {
        if (!deadline.HasValue || now < deadline.Value)
            return false;
        remaining = TimeSpan.Zero;
        deadline = null;
        return true;
    }
}
