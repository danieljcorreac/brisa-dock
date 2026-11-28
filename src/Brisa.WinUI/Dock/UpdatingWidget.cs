using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

/// <summary>
/// Widget whose tile is built with an update callback. <paramref name="interval"/> sets the
/// scheduled cadence (one second by default); explicit refreshes still run immediately.
/// </summary>
internal abstract class UpdatingWidget(string id, TimeSpan? interval = null) : IDockWidget
{
    Action? update;

    public string Id => id;

    public TimeSpan TickInterval => interval ?? TimeSpan.FromSeconds(1);

    protected abstract (FrameworkElement Tile, Action? Update) CreateTile(Action openPanel);

    public FrameworkElement BuildTile(Action openPanel)
    {
        var (tile, refresh) = CreateTile(openPanel);
        update = refresh;
        return tile;
    }

    public void Tick(DateTimeOffset now) => update?.Invoke();

    public abstract void OpenPanel();

    public void Deactivate() => update = null;

    public void Dispose() => Deactivate();
}
