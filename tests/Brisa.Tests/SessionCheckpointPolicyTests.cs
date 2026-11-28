using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class SessionCheckpointPolicyTests
{
    readonly TestClock time = new();
    readonly FocusSession focus = new(new());
    readonly Countdown timer = new();

    [Theory]
    [InlineData(29, false)]
    [InlineData(30, true)]
    public void A_running_timer_requires_thirty_seconds_between_checkpoints(int seconds, bool due)
    {
        var checkpoints = new SessionCheckpointPolicy(time);
        timer.Set(TimeSpan.FromMinutes(2));
        timer.Start(time.Now);
        checkpoints.Capture(new DockSettings(), focus, timer);

        Assert.Equal(due, checkpoints.IsDue(focus, timer, time.Now.AddSeconds(seconds)));
    }

    [Fact]
    public void Capture_persists_both_running_sessions_at_the_injected_time()
    {
        var checkpoints = new SessionCheckpointPolicy(time);
        var settings = new DockSettings();
        timer.Set(TimeSpan.FromMinutes(2));
        timer.Start(time.Now);
        focus.Toggle(time.Now);
        time.Now = time.Now.AddSeconds(12);

        checkpoints.Capture(settings, focus, timer);

        Assert.Equal(108, settings.TimerRemainingSeconds);
        Assert.Equal(focus.Snapshot(time.Now), settings.FocusState);
        Assert.False(checkpoints.IsDue(focus, timer, time.Now));
    }

    [Theory]
    [InlineData(null, 300)]
    [InlineData(0d, 300)]
    [InlineData(0.4d, 300)]
    [InlineData(double.NaN, 300)]
    [InlineData(-5d, 300)]
    [InlineData(42d, 42)]
    public void Restored_timer_resumes_a_remainder_or_shows_the_configured_duration(
        double? saved,
        double expectedSeconds
    ) =>
        Assert.Equal(
            TimeSpan.FromSeconds(expectedSeconds),
            SessionCheckpointPolicy.RestoredTimer(saved, 300)
        );

    [Fact]
    public void A_finished_timer_restores_ready_to_start_again()
    {
        var checkpoints = new SessionCheckpointPolicy(time);
        var settings = new DockSettings { TimerSeconds = 90 };
        timer.Set(TimeSpan.FromSeconds(90));
        timer.Start(time.Now);
        time.Now = time.Now.AddSeconds(95);
        Assert.True(timer.CompleteIfDue(time.Now));

        checkpoints.Capture(settings, focus, timer);

        Assert.Equal(
            TimeSpan.FromSeconds(90),
            SessionCheckpointPolicy.RestoredTimer(
                settings.TimerRemainingSeconds,
                settings.TimerSeconds
            )
        );
    }

    sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
