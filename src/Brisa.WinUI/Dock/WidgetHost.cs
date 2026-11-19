using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

public sealed partial class MainWindow : IDockHost
{
    readonly List<Action> beforeWidgetTicks = [];
    readonly List<Action> afterWidgetTicks = [];
    readonly List<Action> scheduledTicks = [];

    void RegisterPeriodicWork()
    {
        beforeWidgetTicks.Add(metrics.Read);
        beforeWidgetTicks.Add(UpdateAppIndicators);
        beforeWidgetTicks.Add(sessions.TickLocalWidgets);

        afterWidgetTicks.Add(sessions.TickProductivity);
        afterWidgetTicks.Add(() => tasksFeature.Remind(DateTimeOffset.Now));
        afterWidgetTicks.Add(UpdateVisiblePanel);
        afterWidgetTicks.Add(calendarFeature.TickCalendarReminders);

        scheduledTicks.InsertRange(0, [PollReleaseUpdates, PollRunningApps]);
    }

    void UpdateVisiblePanel()
    {
        if (panel?.AppWindow.IsVisible == true)
            livePanelUpdate?.Invoke();
    }

    nint IDockHost.WindowHandle => WinRT.Interop.WindowNative.GetWindowHandle(this);

    Task<T?> IDockHost.PickForPanel<T>(
        object picker,
        Func<Windows.Foundation.IAsyncOperation<T>> choose
    )
        where T : class => PickForPanel(picker, choose);

    void IDockHost.Launch(string target) => Launch(target);

    void IDockHost.ShowMessage(string title, string message) => ShowMessage(title, message);

    void IDockHost.Refresh() => Tick();

    void IDockHost.SetLivePanelUpdate(Action? update) => livePanelUpdate = update;

    bool IDockHost.IsWidgetActive(string id) => widgets.IsActive(id);

    bool IDockHost.QuietNow => QuietNow;
    bool IDockHost.TrayActive => windowsIntegration?.TrayActive == true;

    void IDockHost.RegisterTick(Action tick) => scheduledTicks.Add(tick);

    void IDockHost.RunBackground(string key, Func<CancellationToken, Task> work) =>
        _ = background.RunAsync(key, work, lifetime.Token);

    DockSettings IDockHost.Settings => settings;
    CancellationToken IDockHost.Lifetime => lifetime.Token;
    bool IDockHost.Closing => closing;

    void IDockHost.Save() => Save();

    void IDockHost.RebuildDock() => BuildDock();

    Button IDockHost.Tile(UIElement content, string name, Action action, double width) =>
        Tile(content, name, action, width);

    void IDockHost.ShowPage(
        string id,
        string title,
        string description,
        UIElement body,
        bool wide
    ) => ShowPage(id, title, description, body, wide);

    bool IDockHost.IsPageVisible(string id) => panel?.PageId == id && panel.AppWindow.IsVisible;

    bool IDockHost.Notify(string title, string message) =>
        windowsIntegration?.Notify(title, message) == true;
}
