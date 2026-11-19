using System.Diagnostics;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal interface IDockWidget : IDisposable
{
    string Id { get; }
    TimeSpan TickInterval => TimeSpan.FromSeconds(1);
    FrameworkElement BuildTile(Action openPanel);
    void Tick(DateTimeOffset now);
    void OpenPanel();
    ValueTask OpenPanelAsync()
    {
        OpenPanel();
        return ValueTask.CompletedTask;
    }

    void Activate() { }
    void Deactivate() { }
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
    const int FailureLimit = 3;

    sealed class TickHealth
    {
        public int Failures;
        public long Count;
        public double TotalMs;
        public double MaxMs;
    }

    readonly Dictionary<string, Func<IDockWidget>> factories = new(StringComparer.Ordinal);
    readonly Dictionary<string, IDockWidget> instances = new(StringComparer.Ordinal);
    readonly Dictionary<string, TickHealth> health = new(StringComparer.Ordinal);
    readonly List<IDockWidget> active = [];
    readonly HashSet<string> activeIds = new(StringComparer.Ordinal);
    readonly HashSet<string> previouslyActive = new(StringComparer.Ordinal);
    readonly WidgetCadence cadence = new();
    readonly long origin = Stopwatch.GetTimestamp();

    public void Register(string id, Func<IDockWidget> factory)
    {
        if (WidgetCatalog.Find(id) == null)
            throw new InvalidOperationException($"Unknown widget factory '{id}'.");
        factories.Add(id, factory);
    }

    public void ValidateRegistration()
    {
        foreach (var descriptor in WidgetCatalog.All)
            if (!factories.ContainsKey(descriptor.Id))
                throw new InvalidOperationException($"No widget factory for '{descriptor.Id}'.");
    }

    public void BeginRebuild()
    {
        previouslyActive.UnionWith(activeIds);
        active.Clear();
        activeIds.Clear();
        health.Clear();
        cadence.Reset();
    }

    public void EndRebuild()
    {
        foreach (var id in previouslyActive)
            if (!activeIds.Contains(id))
                Deactivate(id);
        previouslyActive.Clear();
    }

    public bool IsActive(string id) => activeIds.Contains(id);

    public FrameworkElement BuildTile(WidgetDefinition definition)
    {
        string id = definition.Id;
        try
        {
            if (!instances.TryGetValue(id, out var widget))
            {
                widget = factories[id]();
                if (!StringComparer.Ordinal.Equals(widget.Id, id))
                {
                    widget.Dispose();
                    throw new InvalidOperationException(
                        $"Widget factory '{id}' returned '{widget.Id}'."
                    );
                }
                instances.Add(id, widget);
            }
            var tile = widget.BuildTile(() => OpenFromTile(widget));
            if (!activeIds.Contains(id))
            {
                if (!previouslyActive.Contains(id))
                    widget.Activate();
                activeIds.Add(id);
                active.Add(widget);
            }
            health[id] = new();
            cadence.Reset(id);
            return tile;
        }
        catch (Exception error) when (CanIsolate(error))
        {
            BackgroundDiagnostics.Record($"widget:{id}:build", error);
            if (activeIds.Remove(id))
                active.Remove(instances[id]);
            previouslyActive.Remove(id);
            health.Remove(id);
            Deactivate(id);
            return new Border
            {
                Width = definition.Width,
                Height = Ui.DockTileHeight,
                Child = new TextBlock
                {
                    Text = definition.Name,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                },
            };
        }
    }

    public void Tick(DateTimeOffset now, bool immediate)
    {
        var elapsed = Stopwatch.GetElapsedTime(origin);
        foreach (var widget in active)
        {
            if (
                widget.TickInterval <= TimeSpan.FromSeconds(1)
                || cadence.ShouldTick(widget.Id, elapsed, widget.TickInterval, immediate)
            )
                TickWidget(widget, now);
        }
    }

    public void Refresh(string id)
    {
        if (activeIds.Contains(id) && instances.TryGetValue(id, out var widget))
            TickWidget(widget, DateTimeOffset.Now);
    }

    public Dictionary<string, WidgetTickSnapshot> CaptureTickHealth() =>
        health.ToDictionary(
            pair => pair.Key,
            pair => new WidgetTickSnapshot(
                pair.Value.Count,
                pair.Value.Count == 0 ? 0 : pair.Value.TotalMs / pair.Value.Count,
                pair.Value.MaxMs,
                pair.Value.Failures >= FailureLimit
            )
        );

    void TickWidget(IDockWidget widget, DateTimeOffset now)
    {
        var timing = health[widget.Id];
        if (timing.Failures >= FailureLimit)
            return;
        long start = Stopwatch.GetTimestamp();
        try
        {
            widget.Tick(now);
            timing.Failures = 0;
        }
        catch (Exception error) when (CanIsolate(error))
        {
            timing.Failures++;
            BackgroundDiagnostics.Record($"widget:{widget.Id}:tick", error);
        }
        finally
        {
            double elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            timing.Count++;
            timing.TotalMs += elapsed;
            timing.MaxMs = Math.Max(timing.MaxMs, elapsed);
        }
    }

    async void OpenFromTile(IDockWidget widget)
    {
        try
        {
            await widget.OpenPanelAsync();
        }
        catch (Exception error) when (CanIsolate(error))
        {
            BackgroundDiagnostics.Record($"widget:{widget.Id}:panel", error);
        }
    }

    void Deactivate(string id)
    {
        try
        {
            if (instances.TryGetValue(id, out var widget))
                widget.Deactivate();
        }
        catch (Exception error) when (CanIsolate(error))
        {
            BackgroundDiagnostics.Record($"widget:{id}:deactivate", error);
        }
    }

    static bool CanIsolate(Exception error) =>
        error is not (OutOfMemoryException or StackOverflowException or AccessViolationException);

    public void Dispose()
    {
        BeginRebuild();
        EndRebuild();
        foreach (var widget in instances.Values)
            widget.Dispose();
        instances.Clear();
    }
}

internal sealed record WidgetTickSnapshot(long Count, double MeanMs, double MaxMs, bool Disabled);
