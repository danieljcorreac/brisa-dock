using Brisa.Core;

namespace Brisa.WinUI;

internal sealed partial class UsageService : IResidentFeature
{
    readonly IDockSettings preferences;
    readonly IDockPanels panels;
    readonly IDockWork work;
    readonly IDockWindow windowServices;
    readonly IDockTiles tiles;
    readonly string directoryPath;
    readonly UsageData data;
    readonly TimeProvider time;
    DockSettings settings => preferences.Settings;

    public UsageService(
        IDockSettings preferences,
        IDockPanels panels,
        IDockNotifications notifications,
        IDockWork work,
        IDockWindow windowServices,
        IDockTiles tiles,
        string directoryPath,
        TimeProvider time
    )
    {
        this.preferences = preferences;
        this.panels = panels;
        this.work = work;
        this.windowServices = windowServices;
        this.tiles = tiles;
        this.directoryPath = directoryPath;
        this.time = time;
        data = new(preferences, notifications, work, directoryPath, time);
        data.CodexLoading += work.Refresh;
        data.ReadingsChanged += work.Refresh;
    }

    public UsageSnapshot this[string id]
    {
        get => data[id];
        set => data[id] = value;
    }

    public void ResetPoll() => data.ResetPoll();

    public void Poll() => data.Poll();

    public void StopWatching() => data.StopWatching();

    /// <summary>Shutdown: releases the quota sources after background work was cancelled.</summary>
    public void Dispose() => data.Dispose();

    Task RefreshUsageAsync(bool force = false, string? provider = null) =>
        data.RefreshAsync(force, provider);
}
