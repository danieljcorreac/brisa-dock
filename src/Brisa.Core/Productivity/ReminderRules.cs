namespace Brisa.Core;

public static class ReminderRules
{
    static readonly TimeSpan calendarLead = TimeSpan.FromMinutes(15);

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

    public static IEnumerable<CalendarOccurrence> DueCalendarOccurrences(
        IEnumerable<CalendarEvent> events,
        IReadOnlyCollection<string> sentKeys,
        DateTimeOffset now
    ) =>
        CalendarSchedule
            .Between(
                events.Where(e => e.Reminder),
                now,
                now + calendarLead + TimeSpan.FromSeconds(1)
            )
            .Where(occurrence =>
                occurrence.Start - calendarLead <= now
                && (occurrence.Series.RecurrenceIcs != null || !occurrence.Series.ReminderSent)
                && !sentKeys.Contains(occurrence.Key)
            );
}
