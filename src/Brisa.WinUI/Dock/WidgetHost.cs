using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

public sealed partial class MainWindow
    : IDockSettings,
        IDockPanels,
        IDockNotifications,
        IDockWork,
        IDockWindow,
        IDockTiles,
        IDockApplications
{
    readonly PeriodicWork periodic = new();

    // The single widget composition point: one module per domain, listed explicitly. Lazy
    // features are passed as accessors so registration does not create them.
    void RegisterWidgets()
    {
        IWidgetModule[] modules =
        [
            new ApplicationsModule(this, this, this, () => localUtilities, () => metrics),
            new UsageModule(usageFeature),
            new SystemMetricsModule(() => metrics),
            new MediaModule(() => soundFeature, () => mediaFeature),
            new ProductivityModule(tasksFeature, () => notesFeature, sessions),
            new CalendarModule(this, this, calendarFeature, () => localUtilities),
            new WeatherModule(() => weatherFeature),
        ];
        foreach (var module in modules)
            module.Register(widgets);
        widgets.ValidateRegistration();
    }

    void RegisterPeriodicWork()
    {
        RegisterApplicationWork();
        sessions.RegisterPeriodicWork(periodic);
        tasksFeature.RegisterPeriodicWork(periodic);
        periodic.Register(DockTickSlot.LivePanel, UpdateVisiblePanel);
        calendarFeature.RegisterPeriodicWork(periodic);
        RegisterReleaseWork();
        periodic.Register(DockTickSlot.ScheduledSources, () => weather?.Poll());
        periodic.Register(DockTickSlot.ScheduledSources, () => media?.Poll());
        periodic.Register(DockTickSlot.ScheduledSources, usageFeature.Poll);
    }

    void UpdateVisiblePanel()
    {
        if (panel?.AppWindow.IsVisible == true)
            livePanelUpdate?.Invoke();
    }

    nint IDockWindow.WindowHandle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    Task<T?> IDockWindow.PickForPanel<T>(
        object picker,
        Func<Windows.Foundation.IAsyncOperation<T>> choose
    )
        where T : class => PickForPanel(picker, choose);

    void IDockWindow.Launch(string target) => Launch(target, shortcut: false);

    bool IDockWindow.TryLaunch(string target) => TryLaunch(target);

    void IDockPanels.ShowMessage(string title, string message) => ShowMessage(title, message);

    void IDockWork.Refresh() => Tick();

    void IDockWork.RefreshWidget(string id)
    {
        if (!closing)
            widgets.Refresh(id);
    }

    void IDockPanels.SetLivePanelUpdate(Action? update) => livePanelUpdate = update;

    void IDockPanels.ShowLivePage(LiveDockPage page) => ShowLivePage(page);

    void IDockPanels.RefreshLivePage(string id)
    {
        if (panel?.PageId == id)
            UpdateVisiblePanel();
    }

    void ShowLivePage(LiveDockPage page)
    {
        if (closing)
            return;
        ShowPage(page.Id, page.Title, page.Description, page.Body, page.Wide, page.InitialFocus);
        livePanelUpdate = page.Refresh;
        releaseLivePanel = page.Release;
        page.Refresh();
    }

    bool IDockWork.IsWidgetActive(string id) => widgets.IsActive(id);

    bool IDockNotifications.QuietNow => QuietNow;
    bool IDockNotifications.TrayActive => windowsIntegration?.TrayActive == true;

    SystemMetricsFeature CreateSystemMetrics()
    {
        var feature = new SystemMetricsFeature(
            this,
            this,
            this,
            this,
            this,
            new SystemStats(),
            clock
        );
        feature.RegisterPeriodicWork(periodic);
        return feature;
    }

    void IDockWork.RunBackground(string key, Func<CancellationToken, Task> work) =>
        _ = background.RunAsync(key, work, lifetime.Token);

    DockSettings IDockSettings.Settings => settings;
    CancellationToken IDockWork.Lifetime => lifetime.Token;
    bool IDockWork.Closing => closing;

    void IDockSettings.Save() => Save();

    void IDockWork.RebuildDock() => BuildDock();

    Button IDockTiles.Tile(UIElement content, string name, Action action, double width) =>
        Tile(content, name, action, width, DockTileKind.Content);

    void IDockPanels.ShowPage(
        string id,
        string title,
        string description,
        UIElement body,
        bool wide,
        Control? initialFocus
    ) => ShowPage(id, title, description, body, wide, initialFocus);

    bool IDockPanels.IsPageVisible(string id) => panel?.PageId == id && panel.AppWindow.IsVisible;

    double? IDockPanels.PageScrollOffset =>
        panel?.AppWindow.IsVisible == true ? panel.PreviewViewport.VerticalOffset : null;

    void IDockPanels.RestorePageScroll(string id, double offset, Action? settled) =>
        panel?.RestoreScroll(id, offset, settled);

    bool IDockNotifications.Notify(string title, string message) =>
        windowsIntegration?.Notify(title, message) == true;
}
