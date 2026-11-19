namespace Brisa.WinUI;

internal enum DockTickSlot
{
    Metrics,
    ApplicationIndicators,
    LocalWidgets,
    Productivity,
    TaskReminders,
    LivePanel,
    CalendarReminders,
    ReleaseUpdates,
    RunningApplications,
    ScheduledSources,
}

internal sealed class PeriodicWork
{
    readonly List<Action>?[] callbacks = new List<Action>?[(int)DockTickSlot.ScheduledSources + 1];

    public void Register(DockTickSlot slot, Action callback) =>
        (callbacks[(int)slot] ??= []).Add(callback);

    public void Run(DockTickSlot first, DockTickSlot last)
    {
        for (int slot = (int)first; slot <= (int)last; slot++)
            if (callbacks[slot] is { } actions)
                for (int i = 0, count = actions.Count; i < count; i++)
                    actions[i]();
    }
}
