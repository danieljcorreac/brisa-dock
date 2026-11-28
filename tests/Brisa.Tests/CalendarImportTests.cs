using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class CalendarImportTests
{
    static readonly DateTimeOffset start = new(2026, 11, 19, 9, 0, 0, TimeSpan.Zero);

    static CalendarEvent Event(string id, string title, int hour = 9) =>
        new(id, title, start.AddHours(hour - 9), start.AddHours(hour - 8));

    [Fact]
    public void Replaced_lists_the_stored_versions_an_import_would_overwrite()
    {
        var current = new List<CalendarEvent> { Event("a", "Old A"), Event("b", "B") };
        var replaced = ICalendar.Replaced(current, [Event("a", "New A"), Event("c", "C")]);
        Assert.Equal([Event("a", "Old A")], replaced);
    }

    [Fact]
    public void Apply_reports_added_ids_and_previous_versions()
    {
        var current = new List<CalendarEvent> { Event("a", "Old A") };
        var change = ICalendar.Apply(current, [Event("a", "New A"), Event("c", "C")]);
        Assert.Equal(["c"], change.Added);
        Assert.Equal([Event("a", "Old A")], change.Replaced);
        Assert.Equal(["New A", "C"], current.Select(e => e.Title));
    }

    [Fact]
    public void Undo_restores_the_events_as_they_were_before_the_import()
    {
        var before = new List<CalendarEvent>
        {
            Event("a", "Old A") with
            {
                Reminder = true,
                ReminderSent = true,
            },
            Event("b", "B"),
        };
        var current = before.ToList();
        var change = ICalendar.Apply(current, [Event("a", "New A", 11), Event("c", "C")]);
        ICalendar.Undo(current, change);
        Assert.Equal(before, current);
    }

    [Fact]
    public void Undo_keeps_events_added_after_the_import()
    {
        var current = new List<CalendarEvent> { Event("a", "A") };
        var change = ICalendar.Apply(current, [Event("c", "C")]);
        current.Add(Event("d", "D"));
        ICalendar.Undo(current, change);
        Assert.Equal(["A", "D"], current.Select(e => e.Title));
    }

    [Fact]
    public void Undo_brings_back_a_replaced_event_removed_since()
    {
        var current = new List<CalendarEvent> { Event("a", "Old A") };
        var change = ICalendar.Apply(current, [Event("a", "New A")]);
        current.Clear();
        ICalendar.Undo(current, change);
        Assert.Equal([Event("a", "Old A")], current);
    }

    [Fact]
    public void Merge_keeps_its_counts()
    {
        var current = new List<CalendarEvent> { Event("a", "Old A") };
        Assert.Equal((1, 1), ICalendar.Merge(current, [Event("a", "New A"), Event("c", "C")]));
    }
}
