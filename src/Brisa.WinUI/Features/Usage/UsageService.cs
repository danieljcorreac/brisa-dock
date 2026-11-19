using Brisa.Core;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    readonly IDockSettings preferences;
    readonly IDockPanels panels;
    readonly IDockWork work;
    readonly IDockWindow windowServices;
    readonly IDockTiles tiles;
    readonly string directoryPath;
    readonly UsageData data;
    DockSettings settings => preferences.Settings;

    public UsageService(
        IDockSettings preferences,
        IDockPanels panels,
        IDockNotifications notifications,
        IDockWork work,
        IDockWindow windowServices,
        IDockTiles tiles,
        string directoryPath
    )
    {
        this.preferences = preferences;
        this.panels = panels;
        this.work = work;
        this.windowServices = windowServices;
        this.tiles = tiles;
        this.directoryPath = directoryPath;
        data = new(preferences, notifications, work, directoryPath, TimeProvider.System);
        data.CodexLoading += () =>
        {
            work.Refresh();
            if (panels.IsPageVisible(PageIds.Chatgpt))
                ShowUsage(WidgetIds.Chatgpt);
        };
        data.ReadingsChanged += () =>
        {
            work.Refresh();
            if (panels.IsPageVisible(PageIds.Claude))
                ShowUsage(WidgetIds.Claude);
            else if (panels.IsPageVisible(PageIds.Chatgpt))
                ShowUsage(WidgetIds.Chatgpt);
            else if (panels.IsPageVisible(PageIds.AiLimits))
                ShowAggregateUsage();
        };
    }

    public UsageSnapshot this[string id]
    {
        get => data[id];
        set => data[id] = value;
    }

    public void ResetPoll() => data.ResetPoll();

    public void Poll() => data.Poll();

    Task RefreshUsageAsync(bool force = false, string? provider = null) =>
        data.RefreshAsync(force, provider);
}
