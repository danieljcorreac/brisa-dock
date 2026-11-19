using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal interface IDockWidget : IDisposable
{
    string Id { get; }
    FrameworkElement BuildTile();
    void Tick(DateTimeOffset now);
    void OpenPanel();
}

internal interface IDockHost
{
    DockSettings Settings { get; }
    void Save();
    void RebuildDock();
    Button Tile(UIElement content, string name, Action action, double width);
    void ShowPage(string id, string title, string description, UIElement body, bool wide = false);
    bool IsPageVisible(string id);
    bool Notify(string title, string message);
    CancellationToken Lifetime { get; }
    bool Closing { get; }
}

internal sealed class WidgetRegistry : IDisposable
{
    readonly Dictionary<string, Func<IDockWidget>> factories = new(StringComparer.Ordinal);
    readonly Dictionary<string, IDockWidget> instances = new(StringComparer.Ordinal);
    readonly List<IDockWidget> active = [];

    public void Register(string id, Func<IDockWidget> factory) => factories.Add(id, factory);

    public void BeginRebuild() => active.Clear();

    public FrameworkElement BuildTile(WidgetDefinition definition)
    {
        if (!instances.TryGetValue(definition.Id, out var widget))
        {
            widget = factories.TryGetValue(definition.Id, out var factory)
                ? factory()
                : throw new InvalidOperationException(
                    $"No factory registered for widget '{definition.Id}'."
                );
            instances.Add(definition.Id, widget);
        }
        active.Add(widget);
        return widget.BuildTile();
    }

    public void Tick(DateTimeOffset now)
    {
        foreach (var widget in active)
            widget.Tick(now);
    }

    public void Refresh(string id)
    {
        if (instances.TryGetValue(id, out var widget) && active.Contains(widget))
            widget.Tick(DateTimeOffset.Now);
    }

    public void Dispose()
    {
        foreach (var widget in instances.Values)
            widget.Dispose();
        instances.Clear();
        active.Clear();
    }
}
