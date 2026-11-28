using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ShiftedClockTests
{
    static readonly DateTimeOffset Real = new(2026, 11, 28, 17, 45, 0, TimeSpan.Zero);
    static readonly DateTimeOffset Start = new(2026, 11, 28, 7, 30, 0, TimeSpan.Zero);

    [Fact]
    public void It_starts_at_the_chosen_moment()
    {
        var clock = ShiftedClock.StartingAt(new ManualClock(Real), Start);
        Assert.Equal(Start, clock.GetUtcNow());
    }

    [Fact]
    public void It_keeps_the_inner_clock_pace()
    {
        var inner = new ManualClock(Real);
        var clock = ShiftedClock.StartingAt(inner, Start);
        inner.Now += TimeSpan.FromSeconds(90);
        Assert.Equal(Start.AddSeconds(90), clock.GetUtcNow());
    }

    [Fact]
    public void It_reads_local_time_in_the_inner_zone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("plus-one", TimeSpan.FromHours(1), "+1", "+1");
        var clock = ShiftedClock.StartingAt(new ManualClock(Real, zone), Start);
        Assert.Equal(
            new DateTimeOffset(2026, 11, 28, 8, 30, 0, TimeSpan.FromHours(1)),
            clock.GetLocalNow()
        );
    }

    [Fact]
    public void Early_utc_morning_is_yesterday_in_honolulu_seen_from_madrid()
    {
        // The world time review fixture: 07:30 UTC is 08:30 in Madrid and 21:30 the day before
        // at UTC−10.
        var local = Start.ToOffset(TimeSpan.FromHours(1));
        var world = Start.ToOffset(TimeSpan.FromHours(-10));
        Assert.Equal(-1, WorldClock.DayOffset(world, local));
    }

    sealed class ManualClock(DateTimeOffset now, TimeZoneInfo? zone = null) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => zone ?? TimeZoneInfo.Utc;
    }
}
