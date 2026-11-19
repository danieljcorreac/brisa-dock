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
    void Launch(string target);
    void ShowMessage(string title, string message);
    void Refresh();
    void SetLivePanelUpdate(Action? update);
    nint WindowHandle { get; }
    bool IsWidgetActive(string id);
    bool QuietNow { get; }
    bool TrayActive { get; }
    void RegisterTick(Action tick);
    void RunBackground(string key, Func<CancellationToken, Task> work);
    Task<T?> PickForPanel<T>(object picker, Func<Windows.Foundation.IAsyncOperation<T>> choose)
        where T : class;
    CancellationToken Lifetime { get; }
    bool Closing { get; }
}

internal sealed class WidgetRegistry : IDisposable
{
    readonly Dictionary<string, Func<IDockWidget>> factories = new(StringComparer.Ordinal);
    readonly Dictionary<string, IDockWidget> instances = new(StringComparer.Ordinal);
    readonly List<IDockWidget> active = [];
    readonly HashSet<string> activeIds = new(StringComparer.Ordinal);
    readonly WidgetCadence cadence = new();
    readonly long origin = System.Diagnostics.Stopwatch.GetTimestamp();

    public void Register(string id, Func<IDockWidget> factory) => factories.Add(id, factory);

    public void BeginRebuild()
    {
        active.Clear();
        activeIds.Clear();
        cadence.Reset();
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
        cadence.Reset(definition.Id);
        return widget.BuildTile();
    }

    public void Tick(DateTimeOffset now, bool immediate)
    {
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(origin);
        foreach (var widget in active)
        {
            if (
                widget.TickInterval <= TimeSpan.FromSeconds(1)
                || cadence.ShouldTick(widget.Id, elapsed, widget.TickInterval, immediate)
            )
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
