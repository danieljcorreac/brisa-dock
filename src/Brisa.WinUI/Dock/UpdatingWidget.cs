using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal abstract class UpdatingWidget(string id) : IDockWidget
{
    Action? update;

    public string Id => id;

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
