namespace Brisa.Core;

/// <summary>A keyboard move in the month grid.</summary>
public enum CalendarMove
{
    PreviousDay,
    NextDay,
    PreviousWeek,
    NextWeek,
    PreviousMonth,
    NextMonth,
    WeekStart,
    WeekEnd,
}

/// <summary>
/// Pure maths of the calendar panel's month grid: six Monday-first weeks (42 days) around a
/// month, keyboard moves and the number of events touching each visible day.
/// </summary>
public static class CalendarGrid
{
    public const int Days = 42;

    /// <summary>Last day the grid can show selected: December 9999's grid would end past 9999.</summary>
    public static readonly DateTime LastDay = new(9999, 11, 30);

    /// <summary>Keeps a selected day within the range the grid can show.</summary>
    public static DateTime Clamp(DateTime day) => day.Date > LastDay ? LastDay : day.Date;

    /// <summary>First day of the month that contains <paramref name="date"/>.</summary>
    public static DateTime MonthOf(DateTime date) => new(date.Year, date.Month, 1);

    /// <summary>The Monday on or before the first day of <paramref name="month"/>.</summary>
    public static DateTime Start(DateTime month) => CalendarProgress.GridStart(month);

    /// <summary>
    /// The day reached from <paramref name="selected"/> by <paramref name="move"/>: arrows move
    /// one day or one week, Page Up/Down one month (clamped to the last day of a shorter month)
    /// and Home/End to the Monday/Sunday of the same week. Moves stay within the calendar range.
    /// </summary>
    public static DateTime Move(DateTime selected, CalendarMove move)
    {
        var day = selected.Date;
        int weekday = ((int)day.DayOfWeek - (int)DayOfWeek.Monday + 7) % 7;
        int days = move switch
        {
            CalendarMove.PreviousDay => -1,
            CalendarMove.NextDay => 1,
            CalendarMove.PreviousWeek => -7,
            CalendarMove.NextWeek => 7,
            CalendarMove.WeekStart => -weekday,
            CalendarMove.WeekEnd => 6 - weekday,
            _ => 0,
        };
        if (move is CalendarMove.PreviousMonth or CalendarMove.NextMonth)
        {
            int months = move == CalendarMove.NextMonth ? 1 : -1;
            bool fits =
                months > 0 ? day.Year < 9999 || day.Month < 12 : day.Year > 1 || day.Month > 1;
            return fits ? day.AddMonths(months) : day;
        }
        long ticks = day.Ticks + TimeSpan.TicksPerDay * days;
        return ticks < DateTime.MinValue.Ticks ? DateTime.MinValue
            : ticks > DateTime.MaxValue.Date.Ticks ? DateTime.MaxValue.Date
            : new DateTime(ticks);
    }

    /// <summary>
    /// Number of occurrences touching each of the <paramref name="days"/> days from
    /// <paramref name="first"/>, by wall-clock date in <paramref name="zone"/>. An occurrence
    /// touches a day when it starts on or before it and ends after its midnight, so an event
    /// ending exactly at midnight (all-day events) does not spill into the next day. Days without
    /// events are absent.
    /// </summary>
    public static Dictionary<DateTime, int> EventCounts(
        IEnumerable<CalendarOccurrence> occurrences,
        DateTime first,
        int days,
        TimeZoneInfo zone
    )
    {
        var counts = new Dictionary<DateTime, int>();
        var start = first.Date;
        var end = start.AddDays(days);
        foreach (var occurrence in occurrences)
        {
            var from = Wall(occurrence.Start, occurrence.Series.AllDay, zone);
            var to = Wall(occurrence.End, occurrence.Series.AllDay, zone);
            var day = from.Date < start ? start : from.Date;
            for (; day < end && to > day; day = day.AddDays(1))
                counts[day] = counts.GetValueOrDefault(day) + 1;
        }
        return counts;
    }

    /// <summary>
    /// The occurrences touching <paramref name="day"/> by wall-clock date in
    /// <paramref name="zone"/>, with the same rule as <see cref="EventCounts"/>, in their order.
    /// </summary>
    public static IReadOnlyList<CalendarOccurrence> On(
        IEnumerable<CalendarOccurrence> occurrences,
        DateTime day,
        TimeZoneInfo zone
    ) =>
        occurrences
            .Where(o =>
                Wall(o.Start, o.Series.AllDay, zone).Date <= day.Date
                && Wall(o.End, o.Series.AllDay, zone) > day.Date
            )
            .ToArray();

    // All-day bounds are stored as local midnights of the picked dates: keep their wall clock.
    static DateTime Wall(DateTimeOffset instant, bool allDay, TimeZoneInfo zone) =>
        allDay ? instant.DateTime : TimeZoneInfo.ConvertTime(instant, zone).DateTime;
}
