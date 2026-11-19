using Brisa.Core;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    readonly IDockSettings preferences;
    readonly IDockPanels panels;
    readonly IDockNotifications notifications;
    readonly IDockWork work;
    readonly IDockWindow windowServices;
    readonly IDockTiles tiles;
    readonly string directoryPath;
    readonly Dictionary<string, UsageSnapshot> usage = [];
    readonly SemaphoreSlim usageGate = new(1, 1);
    DateTimeOffset lastAiPoll = DateTimeOffset.MinValue;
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
        this.notifications = notifications;
        this.work = work;
        this.windowServices = windowServices;
        this.tiles = tiles;
        this.directoryPath = directoryPath;
        usage[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "Conecta tu plan");
        usage[WidgetIds.Chatgpt] = UsageSnapshot.Empty(WidgetIds.Chatgpt, "Conecta tu plan");
    }

    public UsageSnapshot this[string id]
    {
        get => usage[id];
        set => usage[id] = value;
    }

    public void ResetPoll() => lastAiPoll = DateTimeOffset.MinValue;

    public void Poll()
    {
        if (DateTimeOffset.Now - lastAiPoll > TimeSpan.FromSeconds(5))
            work.RunBackground("usage", _ => RefreshUsageAsync());
    }
}
