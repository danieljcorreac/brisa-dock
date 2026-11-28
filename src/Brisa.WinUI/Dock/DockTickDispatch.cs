using Microsoft.UI.Dispatching;

namespace Brisa.WinUI;

/// <summary>
/// Dispatches the dock's periodic work in slot order around widget updates. Tile work pauses
/// during power suspension, while the session is locked and while the dock is hidden; reminders,
/// sessions and scheduled sources keep running. Metric reads (CPU, memory, battery, network) feed
/// only tiles and live panels, so they pause with the tiles but continue while a panel is shown.
/// </summary>
internal sealed class DockTickDispatch(
    PeriodicWork periodic,
    WidgetRegistry widgets,
    DispatcherQueue dispatcher,
    Func<bool> closing,
    Func<bool?> tilesVisible,
    Func<bool> panelVisible,
    Action refresh,
    TimeProvider clock
)
{
    bool powerSuspended;
    bool sessionLocked;
    bool revealRefreshQueued;

    bool TilesPaused => powerSuspended || sessionLocked;

    public void Tick(bool immediate)
    {
        if (!TilesPaused && (immediate || tilesVisible() != false || panelVisible()))
            periodic.Run(DockTickSlot.Metrics, DockTickSlot.Metrics);
        if (!TilesPaused && tilesVisible() != false)
            periodic.Run(DockTickSlot.ApplicationIndicators, DockTickSlot.ApplicationIndicators);
        periodic.Run(DockTickSlot.LocalWidgets, DockTickSlot.LocalWidgets);
        if (!TilesPaused && (immediate || tilesVisible() != false))
            widgets.Tick(clock.GetLocalNow(), immediate);
        periodic.Run(DockTickSlot.Productivity, DockTickSlot.CalendarReminders);
    }

    public void RunScheduledSources() =>
        periodic.Run(DockTickSlot.ReleaseUpdates, DockTickSlot.ScheduledSources);

    public void SetPowerSuspended(bool suspended)
    {
        if (powerSuspended == suspended)
            return;
        powerSuspended = suspended;
        if (!suspended)
            QueueVisibleTileRefresh();
    }

    public void SetSessionLocked(bool locked)
    {
        if (sessionLocked == locked)
            return;
        sessionLocked = locked;
        if (!locked)
            QueueVisibleTileRefresh();
    }

    public void QueueVisibleTileRefresh()
    {
        if (closing() || revealRefreshQueued)
            return;
        revealRefreshQueued = dispatcher.TryEnqueue(() =>
        {
            revealRefreshQueued = false;
            if (!closing() && !TilesPaused && tilesVisible() == true)
                refresh();
        });
    }
}
