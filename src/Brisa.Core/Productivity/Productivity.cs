namespace Brisa.Core;

public enum FocusPhase
{
    Work,
    ShortBreak,
    LongBreak,
}

public record FocusOptions(
    int WorkMinutes = 25,
    int ShortBreakMinutes = 5,
    int LongBreakMinutes = 15,
    int Rounds = 4,
    bool AutoAdvance = false
)
{
    public FocusOptions Normalize() =>
        this with
        {
            WorkMinutes = Math.Clamp(WorkMinutes, 1, 180),
            ShortBreakMinutes = Math.Clamp(ShortBreakMinutes, 1, 60),
            LongBreakMinutes = Math.Clamp(LongBreakMinutes, 1, 120),
            Rounds = Math.Clamp(Rounds, 1, 12),
        };
}

public record FocusCheckpoint(FocusPhase Phase, int Completed, double RemainingSeconds);

public sealed class FocusSession
{
    readonly Countdown timer = new();
    public FocusOptions Options { get; private set; }
    public FocusPhase Phase { get; private set; }
    public int Completed { get; private set; }
    public bool Running => timer.Running;
    public TimeSpan Duration =>
        TimeSpan.FromMinutes(
            Phase switch
            {
                FocusPhase.ShortBreak => Options.ShortBreakMinutes,
                FocusPhase.LongBreak => Options.LongBreakMinutes,
                _ => Options.WorkMinutes,
            }
        );

    public FocusSession(FocusOptions options)
    {
        Options = options.Normalize();
        Reset();
    }

    public void Configure(FocusOptions options)
    {
        Options = options.Normalize();
        Reset();
    }

    /// <summary>
    /// Applies new durations without losing progress: the phase and completed count stay, the
    /// time already spent in the phase is kept and the remainder is clamped to the new duration
    /// (at least one second, so a phase that is now too long ends on the next tick). A running
    /// session keeps running.
    /// </summary>
    public void Reconfigure(FocusOptions options, DateTimeOffset now)
    {
        bool running = Running;
        var elapsed = Duration - Remaining(now);
        Options = options.Normalize();
        var remaining = Duration - elapsed;
        timer.Set(
            remaining < TimeSpan.FromSeconds(1) ? TimeSpan.FromSeconds(1)
            : remaining > Duration ? Duration
            : remaining
        );
        if (running)
            timer.Start(now);
    }

    /// <summary>
    /// Ends the current phase early without counting it: work moves to the break its round would
    /// have earned, a break moves to work. A running session keeps running.
    /// </summary>
    public void Skip(DateTimeOffset now)
    {
        bool running = Running;
        Phase =
            Phase != FocusPhase.Work ? FocusPhase.Work
            : (Completed + 1) % Options.Rounds == 0 ? FocusPhase.LongBreak
            : FocusPhase.ShortBreak;
        timer.Set(Duration);
        if (running)
            timer.Start(now);
    }

    /// <summary>Round within the current cycle, from 1 to <see cref="FocusOptions.Rounds"/>.</summary>
    public int Round =>
        Phase == FocusPhase.Work ? Completed % Options.Rounds + 1
        : Completed == 0 ? 1
        : Completed % Options.Rounds == 0 ? Options.Rounds
        : Completed % Options.Rounds;

    /// <summary>Whether resetting would lose progress (completed sessions or time spent).</summary>
    public bool HasProgress(DateTimeOffset now) =>
        Completed > 0 || Phase != FocusPhase.Work || Remaining(now) < Duration;

    public void Reset()
    {
        Phase = FocusPhase.Work;
        Completed = 0;
        timer.Set(Duration);
    }

    public TimeSpan Remaining(DateTimeOffset now) => timer.Remaining(now);

    public void Toggle(DateTimeOffset now)
    {
        if (timer.Running)
            timer.Pause(now);
        else
            timer.Start(now);
    }

    public bool Tick(DateTimeOffset now)
    {
        if (!timer.CompleteIfDue(now))
            return false;
        if (Phase == FocusPhase.Work)
        {
            Completed++;
            Phase = Completed % Options.Rounds == 0 ? FocusPhase.LongBreak : FocusPhase.ShortBreak;
        }
        else
            Phase = FocusPhase.Work;
        timer.Set(Duration);
        if (Options.AutoAdvance)
            timer.Start(now);
        return true;
    }

    public FocusCheckpoint Snapshot(DateTimeOffset now) =>
        new(Phase, Completed, Remaining(now).TotalSeconds);

    public void Restore(FocusCheckpoint? saved)
    {
        if (
            saved == null
            || !Enum.IsDefined(saved.Phase)
            || !double.IsFinite(saved.RemainingSeconds)
        )
            return;
        Phase = saved.Phase;
        Completed = Math.Clamp(saved.Completed, 0, 1000000);
        timer.Set(
            TimeSpan.FromSeconds(Math.Clamp(saved.RemainingSeconds, 1, Duration.TotalSeconds))
        );
    }
}

/// <summary>Timer widget options stored through <see cref="DockSettings.SetWidgetOptions{T}"/>.</summary>
public sealed record TimerOptions(bool PresetStarts = false);

public record NoteItem(string Id, string Text, DateTimeOffset UpdatedAt, bool Archived = false);

public static class AlertPolicy
{
    public static bool IsQuiet(DateTime local, bool enabled, int start, int end)
    {
        if (!enabled || start == end)
            return false;
        return start < end
            ? local.Hour >= start && local.Hour < end
            : local.Hour >= start || local.Hour < end;
    }
}
