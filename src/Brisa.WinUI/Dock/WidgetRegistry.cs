using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal interface IDockWidget : IDisposable
{
    string Id { get; }
    TimeSpan TickInterval => TimeSpan.FromSeconds(1);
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
    readonly HashSet<string> activeIds = new(StringComparer.Ordinal);
    readonly Dictionary<string, long> lastTick = new(StringComparer.Ordinal);

    public void Register(string id, Func<IDockWidget> factory) => factories.Add(id, factory);

    public void BeginRebuild()
    {
        active.Clear();
        activeIds.Clear();
        lastTick.Clear();
    }

    public bool IsActive(string id) => activeIds.Contains(id);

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
        if (activeIds.Add(definition.Id))
            active.Add(widget);
        lastTick.Remove(definition.Id);
        return widget.BuildTile();
    }

    public void Tick(DateTimeOffset now)
    {
        long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
        foreach (var widget in active)
        {
            if (
                lastTick.TryGetValue(widget.Id, out var previous)
                && System.Diagnostics.Stopwatch.GetElapsedTime(previous, stamp)
                    + TimeSpan.FromMilliseconds(20)
                    < widget.TickInterval
            )
                continue;
            lastTick[widget.Id] = stamp;
            widget.Tick(now);
        }
    }

    public void Refresh(string id)
    {
        if (activeIds.Contains(id) && instances.TryGetValue(id, out var widget))
            widget.Tick(DateTimeOffset.Now);
    }

    public void Dispose()
    {
        foreach (var widget in instances.Values)
            widget.Dispose();
        instances.Clear();
        BeginRebuild();
    }
}
