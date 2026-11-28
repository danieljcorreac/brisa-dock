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

    sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => Now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
