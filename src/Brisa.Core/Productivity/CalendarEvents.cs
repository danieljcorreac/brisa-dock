namespace Brisa.Core;

public record CalendarEvent(
    string Id,
    string Title,
    DateTimeOffset Start,
    DateTimeOffset End,
    bool AllDay = false,
    bool Archived = false,
    bool Reminder = false,
    bool ReminderSent = false,
    string? ExternalUid = null,
    string? RecurrenceIcs = null
);

public static class CalendarEvents
{
    /// <summary>
    /// Archives or restores event <paramref name="id"/> in place. Returns false when it does not
    /// exist or already has that state.
    /// </summary>
    public static bool SetArchived(List<CalendarEvent> events, string id, bool archived)
    {
        int at = events.FindIndex(e => e.Id == id);
        if (at < 0 || events[at].Archived == archived)
            return false;
        events[at] = events[at] with { Archived = archived };
        return true;
    }

    public static List<CalendarEvent> Normalize(IEnumerable<CalendarEvent>? items) =>
        (items ?? [])
            .Where(e =>
                e != null
                && !string.IsNullOrWhiteSpace(e.Id)
                && !string.IsNullOrWhiteSpace(e.Title)
                && e.End > e.Start
            )
            .DistinctBy(e => e.Id)
            .Take(1000)
            .Select(e => e with { Title = e.Title.Trim()[..Math.Min(e.Title.Trim().Length, 120)] })
            .ToList();
}
