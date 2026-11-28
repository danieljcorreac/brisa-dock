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
}
