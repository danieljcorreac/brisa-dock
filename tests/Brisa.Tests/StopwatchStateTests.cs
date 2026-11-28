using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class StopwatchStateTests
{
    readonly TickClock clock = new();

    StopwatchState Running()
    {
        var stopwatch = new StopwatchState(clock);
        stopwatch.Start();
        return stopwatch;
    }

    [Fact]
    public void Elapsed_time_follows_the_injected_clock()
    {
        var stopwatch = Running();
        clock.Advance(TimeSpan.FromSeconds(90));

        Assert.Equal(TimeSpan.FromSeconds(90), stopwatch.Elapsed);
    }

    [Fact]
    public void A_wall_clock_change_does_not_move_the_stopwatch()
    {
        var stopwatch = Running();
        clock.Advance(TimeSpan.FromSeconds(10));
        clock.Wall = clock.Wall.AddHours(-3);

        Assert.Equal(TimeSpan.FromSeconds(10), stopwatch.Elapsed);
    }

    [Fact]
    public void Pausing_holds_the_time_and_resuming_continues_it()
    {
        var stopwatch = Running();
        clock.Advance(TimeSpan.FromSeconds(5));
        stopwatch.Pause();
        clock.Advance(TimeSpan.FromMinutes(10));
        stopwatch.Start();
        clock.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(TimeSpan.FromSeconds(7), stopwatch.Elapsed);
    }

    [Fact]
    public void Laps_are_recorded_only_while_running()
    {
        var stopwatch = new StopwatchState(clock);

        Assert.False(stopwatch.Lap());
        stopwatch.Start();
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.True(stopwatch.Lap());
        Assert.Equal([TimeSpan.FromSeconds(3)], stopwatch.LapTotals);
    }

    [Fact]
    public void Laps_stop_at_the_cap()
    {
        var stopwatch = Running();
        for (int i = 0; i < StopwatchState.MaxLaps; i++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            stopwatch.Lap();
        }

        Assert.False(stopwatch.CanLap);
        Assert.False(stopwatch.Lap());
        Assert.Equal(StopwatchState.MaxLaps, stopwatch.LapTotals.Count);
    }

    [Fact]
    public void A_reset_can_be_undone_until_the_next_start()
    {
        var stopwatch = Running();
        clock.Advance(TimeSpan.FromSeconds(4));
        stopwatch.Lap();
        clock.Advance(TimeSpan.FromSeconds(6));
        stopwatch.Reset();

        Assert.True(stopwatch.IsZero);
        Assert.True(stopwatch.UndoReset());
        Assert.False(stopwatch.Running);
        Assert.Equal(TimeSpan.FromSeconds(10), stopwatch.Elapsed);
        Assert.Equal([TimeSpan.FromSeconds(4)], stopwatch.LapTotals);
    }

    [Fact]
    public void Starting_again_drops_the_reset_undo()
    {
        var stopwatch = Running();
        clock.Advance(TimeSpan.FromSeconds(4));
        stopwatch.Reset();
        stopwatch.Start();

        Assert.False(stopwatch.CanUndoReset);
        Assert.False(stopwatch.UndoReset());
    }

    [Fact]
    public void Resetting_at_zero_keeps_nothing_to_undo()
    {
        var stopwatch = new StopwatchState(clock);
        stopwatch.Reset();

        Assert.False(stopwatch.CanUndoReset);
    }

    [Fact]
    public void Lap_rows_show_splits_newest_first_and_mark_extremes()
    {
        TimeSpan[] totals =
        [
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(18),
            TimeSpan.FromSeconds(30),
        ];

        var rows = StopwatchState.Rows(totals);

        Assert.Equal(
            [
                new LapRow(3, TimeSpan.FromSeconds(12), TimeSpan.FromSeconds(30), false, true),
                new LapRow(2, TimeSpan.FromSeconds(8), TimeSpan.FromSeconds(18), true, false),
                new LapRow(1, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(10), false, false),
            ],
            rows
        );
    }

    [Fact]
    public void Two_laps_are_not_marked()
    {
        var rows = StopwatchState.Rows([TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(25)]);

        Assert.DoesNotContain(rows, row => row.Fastest || row.Slowest);
    }

    [Fact]
    public void Equal_splits_are_not_marked()
    {
        var rows = StopwatchState.Rows([
            TimeSpan.FromSeconds(5),
            TimeSpan.FromSeconds(10),
            TimeSpan.FromSeconds(15),
        ]);

        Assert.DoesNotContain(rows, row => row.Fastest || row.Slowest);
    }

    sealed class TickClock : TimeProvider
    {
        long ticks;
        public DateTimeOffset Wall { get; set; } = DateTimeOffset.UnixEpoch;

        public void Advance(TimeSpan value)
        {
            ticks += value.Ticks;
            Wall += value;
        }

        public override DateTimeOffset GetUtcNow() => Wall;

        public override long GetTimestamp() => ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
    }
}
