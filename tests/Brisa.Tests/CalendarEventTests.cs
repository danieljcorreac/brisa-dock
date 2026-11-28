using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class CalendarEventTests
{
    static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;
    static readonly DateTime November = new(2026, 11, 1);

    static CalendarEvent Timed(string id, DateTime start, TimeSpan length) =>
        new(id, id, new(start, TimeSpan.Zero), new(start + length, TimeSpan.Zero));

    static Dictionary<DateTime, int> Counts(params CalendarEvent[] events) =>
        CalendarGrid.EventCounts(
            CalendarSchedule.Between(
                events,
                new(CalendarGrid.Start(November), TimeSpan.Zero),
                new(CalendarGrid.Start(November).AddDays(CalendarGrid.Days), TimeSpan.Zero)
            ),
            CalendarGrid.Start(November),
            CalendarGrid.Days,
            Utc
        );

    [Fact]
    public void Timed_events_count_on_their_day_only()
    {
        var counts = Counts(Timed("a", new(2026, 11, 19, 9, 0, 0), TimeSpan.FromHours(1)));
        Assert.Equal(new Dictionary<DateTime, int> { [new(2026, 11, 19)] = 1 }, counts);
    }

    [Fact]
    public void Events_crossing_midnight_count_on_both_days()
    {
        var counts = Counts(Timed("a", new(2026, 11, 19, 23, 0, 0), TimeSpan.FromHours(2)));
        Assert.Equal([new(2026, 11, 19), new(2026, 11, 20)], counts.Keys.Order());
    }

    [Fact]
    public void All_day_event_end_is_exclusive_at_midnight()
    {
        var item = new CalendarEvent(
            "day",
            "Day",
            new(new DateTime(2026, 11, 19), TimeSpan.Zero),
            new(new DateTime(2026, 11, 20), TimeSpan.Zero),
            AllDay: true
        );
        Assert.Equal([new DateTime(2026, 11, 19)], Counts(item).Keys);
    }

    [Fact]
    public void Several_events_on_a_day_are_counted()
    {
        var counts = Counts(
            Timed("a", new(2026, 11, 19, 9, 0, 0), TimeSpan.FromHours(1)),
            Timed("b", new(2026, 11, 19, 15, 0, 0), TimeSpan.FromHours(1))
        );
        Assert.Equal(2, counts[new(2026, 11, 19)]);
    }

    [Fact]
    public void Recurring_events_count_on_each_visible_occurrence()
    {
        var series = CalendarSchedule.WithRule(
            Timed("w", new(2026, 11, 2, 9, 0, 0), TimeSpan.FromHours(1)),
            "FREQ=WEEKLY;INTERVAL=1"
        );
        // Mondays shown in the November 2026 grid (26 Oct to 6 Dec): 2, 9, 16, 23, 30 Nov.
        Assert.Equal(5, Counts(series).Count);
    }

    [Fact]
    public void Events_outside_the_grid_are_ignored()
    {
        var counts = CalendarGrid.EventCounts(
            [
                new CalendarOccurrence(
                    Timed("a", new(2026, 12, 25, 9, 0, 0), TimeSpan.FromHours(1)),
                    "a",
                    new(new DateTime(2026, 12, 25, 9, 0, 0), TimeSpan.Zero),
                    new(new DateTime(2026, 12, 25, 10, 0, 0), TimeSpan.Zero)
                ),
            ],
            CalendarGrid.Start(November),
            CalendarGrid.Days,
            Utc
        );
        Assert.Empty(counts);
    }

    [Fact]
    public void The_day_list_matches_the_day_counts()
    {
        var late = Timed("late", new(2026, 11, 19, 23, 0, 0), TimeSpan.FromHours(2));
        var other = Timed("other", new(2026, 11, 21, 9, 0, 0), TimeSpan.FromHours(1));
        var occurrences = CalendarSchedule.Between(
            [late, other],
            new(new DateTime(2026, 11, 1), TimeSpan.Zero),
            new(new DateTime(2026, 12, 1), TimeSpan.Zero)
        );
        Assert.Equal(
            ["late"],
            CalendarGrid.On(occurrences, new(2026, 11, 20), Utc).Select(o => o.Series.Id)
        );
    }

    [Fact]
    public void Archived_events_are_not_counted()
    {
        var item = Timed("a", new(2026, 11, 19, 9, 0, 0), TimeSpan.FromHours(1)) with
        {
            Archived = true,
        };
        Assert.Empty(Counts(item));
    }

    [Fact]
    public void Archiving_changes_only_the_flag_and_can_be_undone()
    {
        var original = Timed("a", new(2026, 11, 19, 9, 0, 0), TimeSpan.FromHours(1));
        var events = new List<CalendarEvent> { original };
        Assert.True(CalendarEvents.SetArchived(events, "a", true));
        Assert.True(events[0].Archived);
        Assert.True(CalendarEvents.SetArchived(events, "a", false));
        Assert.Equal(original, events[0]);
    }

    [Theory]
    [InlineData("missing", true)]
    [InlineData("a", false)]
    public void Archiving_reports_no_change(string id, bool archived)
    {
        var events = new List<CalendarEvent>
        {
            Timed("a", new(2026, 11, 19, 9, 0, 0), TimeSpan.FromHours(1)),
        };
        Assert.False(CalendarEvents.SetArchived(events, id, archived));
    }

    [Fact]
    public void Normalization_preserves_valid_unique_events()
    {
        var item = Timed("a", new(2026, 11, 19, 9, 0, 0), TimeSpan.FromHours(1));
        Assert.Single(
            CalendarEvents.Normalize([item, item, item with { Id = "invalid", End = item.Start }])
        );
    }
}
