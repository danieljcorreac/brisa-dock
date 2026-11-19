using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal sealed class TileWidget(
    string id,
    Func<Action, (FrameworkElement Tile, Action? Update)> build,
    Action open
) : IDockWidget
{
    Action? update;

    public string Id => id;

    public FrameworkElement BuildTile()
    {
        var result = build(OpenPanel);
        update = result.Update;
        return result.Tile;
    }

    public void Tick(DateTimeOffset now) => update?.Invoke();

    public void OpenPanel() => open();

    public void Dispose() => update = null;
}
