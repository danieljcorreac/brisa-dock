using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ReminderRulesTests
{
    static readonly DateTimeOffset now = new(2026, 11, 19, 20, 0, 0, TimeSpan.Zero);
    static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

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

    static bool TimedDue(int startSeconds) =>
        ReminderRules
            .DueCalendarOccurrences(
                [
                    new CalendarEvent(
                        "event",
                        "Fixture",
                        now.AddSeconds(startSeconds),
                        now.AddSeconds(startSeconds).AddHours(1),
                        Reminder: true
                    ),
                ],
                [],
                now,
                TimeZoneInfo.Utc
            )
            .Any();

    [Theory]
    [InlineData(0, true)]
    [InlineData(-60, true)]
    [InlineData(-120, true)]
    [InlineData(-121, false)]
    [InlineData(-1800, false)]
    public void Timed_reminders_skip_events_already_in_progress(int startSeconds, bool expected) =>
        Assert.Equal(expected, TimedDue(startSeconds));

    [Fact]
    public void A_missed_lead_window_catches_up_while_the_event_is_still_ahead()
    {
        // Quiet hours (or sleep) hid the check at 15 minutes before; 5 minutes before still fires.
        Assert.True(TimedDue(300));
    }

    [Fact]
    public void A_missed_reminder_is_dropped_once_the_event_has_started()
    {
        // Quiet hours ended ten minutes into the event: no reminder for something under way.
        Assert.False(TimedDue(-600));
    }

    [Fact]
    public void Recurring_occurrences_in_progress_get_no_reminder()
    {
        var first = now.AddDays(-7).AddMinutes(-30);
        var series = CalendarSchedule.WithRule(
            new CalendarEvent("weekly", "Weekly", first, first.AddHours(1), Reminder: true),
            "FREQ=WEEKLY;INTERVAL=1"
        );
        Assert.Empty(ReminderRules.DueCalendarOccurrences([series], [], now, TimeZoneInfo.Utc));
    }

    static CalendarEvent AllDay(DateTime day, int days = 1) =>
        new(
            "all-day",
            "Holiday",
            new DateTimeOffset(day, TimeSpan.Zero),
            new DateTimeOffset(day.AddDays(days), TimeSpan.Zero),
            AllDay: true,
            Reminder: true
        );

    [Theory]
    [InlineData(8, 59, false)]
    [InlineData(9, 0, true)]
    [InlineData(20, 0, true)]
    [InlineData(23, 59, true)]
    public void All_day_reminders_are_due_from_nine_on_their_day(
        int hour,
        int minute,
        bool expected
    )
    {
        var at = new DateTimeOffset(2026, 11, 19, hour, minute, 0, TimeSpan.Zero);
        Assert.Equal(
            expected,
            ReminderRules
                .DueCalendarOccurrences([AllDay(new(2026, 11, 19))], [], at, TimeZoneInfo.Utc)
                .Any()
        );
    }

    [Fact]
    public void All_day_reminders_are_not_due_the_evening_before()
    {
        var evening = new DateTimeOffset(2026, 11, 18, 23, 50, 0, TimeSpan.Zero);
        Assert.Empty(
            ReminderRules.DueCalendarOccurrences(
                [AllDay(new(2026, 11, 19))],
                [],
                evening,
                TimeZoneInfo.Utc
            )
        );
    }

    [Fact]
    public void Multi_day_all_day_events_remind_on_their_first_day_only()
    {
        var secondDay = new DateTimeOffset(2026, 11, 20, 10, 0, 0, TimeSpan.Zero);
        Assert.Empty(
            ReminderRules.DueCalendarOccurrences(
                [AllDay(new(2026, 11, 19), 3)],
                [],
                secondDay,
                TimeZoneInfo.Utc
            )
        );
    }

    [Fact]
    public void All_day_reminders_use_the_local_wall_date()
    {
        // Stored at Madrid midnight (+01:00); 08:30 UTC is 09:30 in Madrid on the same day.
        var item = new CalendarEvent(
            "all-day",
            "Holiday",
            new DateTimeOffset(2026, 11, 19, 0, 0, 0, TimeSpan.FromHours(1)),
            new DateTimeOffset(2026, 11, 20, 0, 0, 0, TimeSpan.FromHours(1)),
            AllDay: true,
            Reminder: true
        );
        var at = new DateTimeOffset(2026, 11, 19, 8, 30, 0, TimeSpan.Zero);
        Assert.Single(ReminderRules.DueCalendarOccurrences([item], [], at, Madrid));
    }

    [Theory]
    [InlineData(900, 15)]
    [InlineData(850, 15)]
    [InlineData(840, 14)]
    [InlineData(1, 1)]
    [InlineData(0, 0)]
    [InlineData(-30, 0)]
    public void Minutes_until_round_up_and_stop_at_zero(int seconds, int expected) =>
        Assert.Equal(expected, ReminderRules.MinutesUntil(now.AddSeconds(seconds), now));
}
