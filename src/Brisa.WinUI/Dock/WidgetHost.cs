using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

public sealed partial class MainWindow : IDockHost
{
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

    sealed class LegacyWidget(MainWindow window, WidgetDefinition definition) : IDockWidget
    {
        public string Id => definition.Id;

        public FrameworkElement BuildTile() => window.BuildWidget(definition);

        public void Tick(DateTimeOffset now)
        {
            if (window.updates.TryGetValue(Id, out var update))
                update();
        }

        public void OpenPanel() =>
            throw new NotSupportedException(
                "Legacy widgets open panels through their tile handlers."
            );

        public void Dispose() { }
    }
}
