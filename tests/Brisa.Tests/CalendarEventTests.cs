using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class CalendarEventTests
{
    static CalendarEvent LocalEvent(DateTime localDay) =>
        new(
            "fixture",
            "Event",
            new DateTimeOffset(localDay.AddHours(9)),
            new DateTimeOffset(localDay.AddHours(10)),
            Reminder: true
        );

    [Fact]
    public void Events_occur_only_on_overlapping_local_dates()
    {
        var localDay = DateTime.Today;
        var localEvent = LocalEvent(localDay);
        Assert.True(
            CalendarEvents.OccursOn(localEvent, localDay)
                && !CalendarEvents.OccursOn(localEvent, localDay.AddDays(1)),
            "Calendar events occur only on overlapping local dates"
        );
    }

    [Fact]
    public void All_day_event_end_is_exclusive_at_midnight()
    {
        var localDay = DateTime.Today;
        var allDayEvent = LocalEvent(localDay) with
        {
            Start = new DateTimeOffset(localDay),
            End = new DateTimeOffset(localDay.AddDays(1)),
            AllDay = true,
        };
        Assert.True(
            CalendarEvents.OccursOn(allDayEvent, localDay)
                && !CalendarEvents.OccursOn(allDayEvent, localDay.AddDays(1)),
            "All-day event end is exclusive at midnight"
        );
    }

    [Fact]
    public void Reminders_respect_lead_time_sent_state_and_event_expiry()
    {
        var localEvent = LocalEvent(DateTime.Today);
        Assert.True(
            CalendarEvents.ReminderDue(localEvent, localEvent.Start.AddMinutes(-15))
                && !CalendarEvents.ReminderDue(localEvent, localEvent.Start.AddMinutes(-16))
                && !CalendarEvents.ReminderDue(
                    localEvent with
                    {
                        ReminderSent = true,
                    },
                    localEvent.Start
                )
                && !CalendarEvents.ReminderDue(localEvent, localEvent.End),
            "Calendar reminders respect lead time, sent state and event expiry"
        );
    }

    [Fact]
    public void Archive_and_normalization_preserve_valid_unique_events()
    {
        var localDay = DateTime.Today;
        var localEvent = LocalEvent(localDay);
        Assert.True(
            !CalendarEvents.OccursOn(localEvent with { Archived = true }, localDay)
                && CalendarEvents
                    .Normalize([
                        localEvent,
                        localEvent,
                        localEvent with
                        {
                            Id = "invalid",
                            End = localEvent.Start,
                        },
                    ])
                    .Count == 1,
            "Calendar archive and normalization preserve valid unique events"
        );
    }
}
