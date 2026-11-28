using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class FocusSessionTests
{
    static readonly DateTimeOffset Start = DateTimeOffset.FromUnixTimeSeconds(2000);

    static FocusSession Session(bool automatic = false) =>
        new(new(WorkMinutes: 25, ShortBreakMinutes: 5, LongBreakMinutes: 15, Rounds: 2, automatic));

    [Fact]
    public void Skipping_work_moves_to_a_short_break_without_counting_it()
    {
        var focus = Session();

        focus.Skip(Start);

        Assert.Equal(FocusPhase.ShortBreak, focus.Phase);
        Assert.Equal(0, focus.Completed);
        Assert.Equal(TimeSpan.FromMinutes(5), focus.Remaining(Start));
    }

    [Fact]
    public void Skipping_the_last_round_moves_to_the_long_break()
    {
        var focus = Session();
        focus.Toggle(Start);
        focus.Tick(Start.AddMinutes(25));
        focus.Skip(Start.AddMinutes(25));

        focus.Skip(Start.AddMinutes(26));

        Assert.Equal(FocusPhase.LongBreak, focus.Phase);
        Assert.Equal(1, focus.Completed);
    }

    [Fact]
    public void Skipping_a_break_returns_to_work()
    {
        var focus = Session();
        focus.Skip(Start);

        focus.Skip(Start);

        Assert.Equal(FocusPhase.Work, focus.Phase);
        Assert.Equal(TimeSpan.FromMinutes(25), focus.Remaining(Start));
    }

    [Fact]
    public void Skipping_keeps_a_running_session_running()
    {
        var focus = Session();
        focus.Toggle(Start);

        focus.Skip(Start.AddMinutes(3));

        Assert.True(focus.Running);
        Assert.Equal(TimeSpan.FromMinutes(4), focus.Remaining(Start.AddMinutes(4)));
    }

    [Fact]
    public void Reconfiguring_keeps_the_phase_count_and_time_spent()
    {
        var focus = Session();
        focus.Toggle(Start);
        focus.Tick(Start.AddMinutes(25));
        focus.Skip(Start.AddMinutes(25));
        focus.Toggle(Start.AddMinutes(26));

        focus.Reconfigure(focus.Options with { WorkMinutes = 30 }, Start.AddMinutes(36));

        Assert.Equal(FocusPhase.Work, focus.Phase);
        Assert.Equal(1, focus.Completed);
        Assert.True(focus.Running);
        Assert.Equal(TimeSpan.FromMinutes(20), focus.Remaining(Start.AddMinutes(36)));
    }

    [Fact]
    public void Shortening_below_the_time_spent_ends_the_phase_on_the_next_tick()
    {
        var focus = Session();
        focus.Toggle(Start);

        focus.Reconfigure(focus.Options with { WorkMinutes = 10 }, Start.AddMinutes(12));

        Assert.Equal(TimeSpan.FromSeconds(1), focus.Remaining(Start.AddMinutes(12)));
        Assert.True(focus.Tick(Start.AddMinutes(12).AddSeconds(1)));
        Assert.Equal(1, focus.Completed);
    }

    [Fact]
    public void Reconfiguring_a_paused_session_keeps_it_paused()
    {
        var focus = Session();

        focus.Reconfigure(focus.Options with { WorkMinutes = 50 }, Start);

        Assert.False(focus.Running);
        Assert.Equal(TimeSpan.FromMinutes(50), focus.Remaining(Start));
    }

    [Theory]
    [InlineData(FocusPhase.Work, 0, 1)]
    [InlineData(FocusPhase.Work, 1, 2)]
    [InlineData(FocusPhase.Work, 2, 1)]
    [InlineData(FocusPhase.ShortBreak, 0, 1)]
    [InlineData(FocusPhase.ShortBreak, 1, 1)]
    [InlineData(FocusPhase.LongBreak, 2, 2)]
    public void Round_counts_within_the_cycle(FocusPhase phase, int completed, int round)
    {
        var focus = Session();
        focus.Restore(new(phase, completed, 60));

        Assert.Equal(round, focus.Round);
    }

    [Fact]
    public void A_fresh_cycle_has_no_progress_to_lose() =>
        Assert.False(Session().HasProgress(Start));

    [Fact]
    public void Time_spent_counts_as_progress()
    {
        var focus = Session();
        focus.Toggle(Start);

        Assert.True(focus.HasProgress(Start.AddSeconds(5)));
    }

    [Theory]
    [InlineData(-30d, 1)]
    [InlineData(1e9, 25 * 60)]
    [InlineData(double.PositiveInfinity, 25 * 60)]
    public void Restore_clamps_out_of_range_remainders(double saved, double expected)
    {
        var focus = Session();
        focus.Restore(new(FocusPhase.Work, 0, saved));

        Assert.Equal(TimeSpan.FromSeconds(expected), focus.Remaining(Start));
    }

    [Fact]
    public void Restore_ignores_an_unknown_phase()
    {
        var focus = Session();
        focus.Restore(new((FocusPhase)42, 3, 60));

        Assert.Equal(FocusPhase.Work, focus.Phase);
        Assert.Equal(0, focus.Completed);
    }

    [Fact]
    public void Restore_clamps_a_negative_completed_count()
    {
        var focus = Session();
        focus.Restore(new(FocusPhase.ShortBreak, -5, 60));

        Assert.Equal(0, focus.Completed);
    }

    [Fact]
    public void A_tick_after_a_long_suspension_completes_one_phase()
    {
        var focus = Session(automatic: true);
        focus.Toggle(Start);

        Assert.True(focus.Tick(Start.AddHours(6)));
        Assert.Equal(FocusPhase.ShortBreak, focus.Phase);
        Assert.Equal(1, focus.Completed);
        // The next phase starts at wake-up, not at the missed deadline.
        Assert.Equal(TimeSpan.FromMinutes(5), focus.Remaining(Start.AddHours(6)));
        Assert.False(focus.Tick(Start.AddHours(6)));
    }
}
