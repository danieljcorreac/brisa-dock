namespace Brisa.Core;

public static class ReminderRules
{
    /// <summary>How long before a timed event its reminder is due.</summary>
    public static readonly TimeSpan CalendarLead = TimeSpan.FromMinutes(15);

    /// <summary>
    /// A timed event that started at most this long ago still gets its reminder ("now"), so a
    /// late tick or a wake from sleep right at the start is not lost. Events that started earlier
    /// are already in progress and get no reminder.
    /// </summary>
    public static readonly TimeSpan CalendarGrace = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Local time of day from which an all-day event's reminder is due, on the first day of the
    /// event only. Before that time (and on later days of a multi-day event) nothing is due.
    /// </summary>
    public static readonly TimeSpan AllDayReminderTime = TimeSpan.FromHours(9);

    public static bool IsDue(TodoItem task, DateTimeOffset now) =>
        !task.Archived && !task.Done && !task.ReminderSent && task.RemindAt <= now;

    /// <summary>Positions of the tasks whose reminder is due now, in list order.</summary>
    public static int[] DueTasks(IReadOnlyList<TodoItem> tasks, DateTimeOffset now) =>
        Enumerable.Range(0, tasks.Count).Where(i => IsDue(tasks[i], now)).ToArray();

    /// <summary>
    /// More than this many reminders due at once (after sleep or a restart) are announced as one
    /// notification instead of one each.
    /// </summary>
    public const int SeparateTaskReminders = 2;

    /// <summary>
    /// Occurrences whose reminder is due at <paramref name="now"/> and was not sent yet. A timed
    /// occurrence is due from <see cref="CalendarLead"/> before its start until
    /// <see cref="CalendarGrace"/> after it; an all-day occurrence from
    /// <see cref="AllDayReminderTime"/> until the end of its first day, in
    /// <paramref name="zone"/> (the local zone by default). Checks that could not run (quiet
    /// hours, sleep) catch up within those windows only, so an event already in progress never
    /// triggers a reminder.
    /// </summary>
    public static IEnumerable<CalendarOccurrence> DueCalendarOccurrences(
        IEnumerable<CalendarEvent> events,
        IReadOnlyCollection<string> sentKeys,
        DateTimeOffset now,
        TimeZoneInfo? zone = null
    ) =>
        CalendarSchedule
            .Between(
                events.Where(e => e.Reminder),
                now - CalendarGrace,
                now + CalendarLead + TimeSpan.FromSeconds(1)
            )
            .Where(occurrence =>
                IsCalendarDue(occurrence, now, zone ?? TimeZoneInfo.Local)
                && (occurrence.Series.RecurrenceIcs != null || !occurrence.Series.ReminderSent)
                && !sentKeys.Contains(occurrence.Key)
            );

    /// <summary>Whether <paramref name="now"/> falls in the occurrence's reminder window.</summary>
    public static bool IsCalendarDue(
        CalendarOccurrence occurrence,
        DateTimeOffset now,
        TimeZoneInfo zone
    )
    {
        if (!occurrence.Series.AllDay)
            return occurrence.Start - CalendarLead <= now
                && occurrence.Start >= now - CalendarGrace;
        // All-day starts are stored as the picked date at local midnight; the wall-clock date is
        // the event's day even if the offset changed since (travel, daylight saving).
        var local = TimeZoneInfo.ConvertTime(now, zone).DateTime;
        return local.Date == occurrence.Start.DateTime.Date
            && local.TimeOfDay >= AllDayReminderTime;
    }

    /// <summary>
    /// Whole minutes from <paramref name="now"/> until <paramref name="start"/>, rounded up so a
    /// reminder 14 min 10 s ahead reads "15 min"; 0 once the start is reached.
    /// </summary>
    public static int MinutesUntil(DateTimeOffset start, DateTimeOffset now) =>
        start <= now ? 0 : (int)Math.Ceiling((start - now).TotalMinutes - 1e-9);
}
