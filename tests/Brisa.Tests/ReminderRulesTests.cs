using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ReminderRulesTests
{
    static readonly DateTimeOffset now = new(2026, 11, 19, 20, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, false, false, false, true)]
    [InlineData(0, false, false, false, true)]
    [InlineData(1, false, false, false, false)]
    [InlineData(null, false, false, false, false)]
    [InlineData(0, true, false, false, false)]
    [InlineData(0, false, true, false, false)]
    [InlineData(0, false, false, true, false)]
    public void Task_reminder_requires_a_due_open_unsent_task(
        int? seconds,
        bool archived,
        bool done,
        bool sent,
        bool expected
    )
    {
        var task = new TodoItem("task", "Fixture")
        {
            RemindAt = seconds is int offset ? now.AddSeconds(offset) : null,
            Archived = archived,
            Done = done,
            ReminderSent = sent,
        };
        Assert.Equal(expected, ReminderRules.IsDue(task, now));
    }

    [Theory]
    [InlineData(900, true, false, false, false, true)]
    [InlineData(901, true, false, false, false, false)]
    [InlineData(900, false, false, false, false, false)]
    [InlineData(900, true, true, false, false, false)]
    [InlineData(900, true, false, true, false, false)]
    [InlineData(900, true, false, false, true, false)]
    public void Calendar_reminders_respect_lead_time_and_delivery_history(
        int seconds,
        bool reminder,
        bool archived,
        bool sent,
        bool sentKey,
        bool expected
    )
    {
        var start = now.AddSeconds(seconds);
        var item = new CalendarEvent(
            "event",
            "Fixture",
            start,
            start.AddHours(1),
            Archived: archived,
            Reminder: reminder,
            ReminderSent: sent
        );
        string[] keys = sentKey ? [$"event:{start.UtcTicks}"] : [];
        Assert.Equal(expected, ReminderRules.DueCalendarOccurrences([item], keys, now).Any());
    }
}
