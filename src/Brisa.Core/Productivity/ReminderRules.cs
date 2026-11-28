namespace Brisa.Core;

public static class ReminderRules
{
    static readonly TimeSpan calendarLead = TimeSpan.FromMinutes(15);

    public static bool IsDue(TodoItem task, DateTimeOffset now) =>
        !task.Archived && !task.Done && !task.ReminderSent && task.RemindAt <= now;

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
