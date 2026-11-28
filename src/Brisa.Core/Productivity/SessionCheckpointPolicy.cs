namespace Brisa.Core;

public sealed class SessionCheckpointPolicy(TimeProvider time)
{
    DateTimeOffset lastCheckpoint;

    public bool IsDue(FocusSession focus, Countdown timer, DateTimeOffset now) =>
        (focus.Running || timer.Running) && now - lastCheckpoint >= TimeSpan.FromSeconds(30);

    public void Capture(DockSettings settings, FocusSession focus, Countdown timer)
    {
        var now = time.GetLocalNow();
        lastCheckpoint = now;
        settings.FocusState = focus.Snapshot(now);
        settings.TimerRemainingSeconds = timer.Remaining(now).TotalSeconds;
    }

    /// <summary>
    /// Time the timer shows after a restart. A saved remainder is resumed paused; a finished
    /// (under one second), missing or damaged remainder shows the configured duration, ready to
    /// start again.
    /// </summary>
    public static TimeSpan RestoredTimer(double? remainingSeconds, int configuredSeconds) =>
        remainingSeconds is double remaining && double.IsFinite(remaining) && remaining >= 1
            ? TimeSpan.FromSeconds(Math.Min(remaining, 359999))
            : TimeSpan.FromSeconds(Math.Clamp(configuredSeconds, 1, 359999));
}
