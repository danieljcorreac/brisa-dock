using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class CalendarGridTests
{
    [Theory]
    [InlineData("2026-11-19", CalendarMove.NextDay, "2026-11-20")]
    [InlineData("2026-11-19", CalendarMove.PreviousDay, "2026-11-18")]
    [InlineData("2026-11-30", CalendarMove.NextDay, "2026-12-01")]
    [InlineData("2026-12-01", CalendarMove.PreviousDay, "2026-11-30")]
    [InlineData("2026-11-19", CalendarMove.NextWeek, "2026-11-26")]
    [InlineData("2026-11-26", CalendarMove.NextWeek, "2026-12-03")]
    [InlineData("2026-11-03", CalendarMove.PreviousWeek, "2026-10-27")]
    [InlineData("2026-12-31", CalendarMove.NextDay, "2027-01-01")]
    [InlineData("2026-11-19", CalendarMove.NextMonth, "2026-12-19")]
    [InlineData("2026-01-31", CalendarMove.NextMonth, "2026-02-28")]
    [InlineData("2024-01-31", CalendarMove.NextMonth, "2024-02-29")]
    [InlineData("2026-03-31", CalendarMove.PreviousMonth, "2026-02-28")]
    [InlineData("2026-01-15", CalendarMove.PreviousMonth, "2025-12-15")]
    [InlineData("2026-11-19", CalendarMove.WeekStart, "2026-11-16")]
    [InlineData("2026-11-19", CalendarMove.WeekEnd, "2026-11-22")]
    [InlineData("2026-11-16", CalendarMove.WeekStart, "2026-11-16")]
    [InlineData("2026-11-22", CalendarMove.WeekEnd, "2026-11-22")]
    [InlineData("2026-11-01", CalendarMove.WeekStart, "2026-10-26")]
    public void Keyboard_moves_follow_days_weeks_and_months(
        string from,
        CalendarMove move,
        string expected
    ) => Assert.Equal(DateTime.Parse(expected), CalendarGrid.Move(DateTime.Parse(from), move));

    [Theory]
    [InlineData(CalendarMove.PreviousDay)]
    [InlineData(CalendarMove.PreviousWeek)]
    [InlineData(CalendarMove.PreviousMonth)]
    [InlineData(CalendarMove.WeekStart)]
    public void Moves_stop_at_the_first_calendar_day(CalendarMove move) =>
        Assert.Equal(DateTime.MinValue, CalendarGrid.Move(DateTime.MinValue, move));

    [Theory]
    [InlineData(CalendarMove.NextDay)]
    [InlineData(CalendarMove.NextWeek)]
    [InlineData(CalendarMove.NextMonth)]
    public void Moves_stop_at_the_last_calendar_day(CalendarMove move) =>
        Assert.Equal(DateTime.MaxValue.Date, CalendarGrid.Move(DateTime.MaxValue.Date, move));

    [Theory]
    [InlineData("9999-12-31", "9999-11-30")]
    [InlineData("9999-11-30", "9999-11-30")]
    [InlineData("2026-11-19", "2026-11-19")]
    public void Selection_stays_within_a_month_whose_grid_fits(string day, string expected) =>
        Assert.Equal(DateTime.Parse(expected), CalendarGrid.Clamp(DateTime.Parse(day)));

    [Fact]
    public void The_month_of_a_day_starts_on_its_first()
    {
        Assert.Equal(new DateTime(2026, 2, 1), CalendarGrid.MonthOf(new(2026, 2, 28, 13, 0, 0)));
    }

    [Theory]
    [InlineData("2026-11-01", "2026-10-26")]
    [InlineData("2026-06-01", "2026-06-01")]
    [InlineData("2026-03-01", "2026-02-23")]
    public void A_grid_starts_on_the_monday_before_the_first(string month, string expected) =>
        Assert.Equal(DateTime.Parse(expected), CalendarGrid.Start(DateTime.Parse(month)));
}
