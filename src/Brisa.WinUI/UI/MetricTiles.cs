using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal static class MetricTiles
{
    internal static WidgetDefinition Definition(string id) =>
        WidgetCatalog.Find(id) ?? throw new InvalidOperationException($"Unknown widget '{id}'.");

    internal enum MetricShape
    {
        Plain,
        CaptionSpacing,
        Tasks,
    }

    internal static (FrameworkElement Tile, Action? Update) BuildMetricTile(
        IDockTiles tiles,
        WidgetDefinition d,
        Action action,
        MetricShape shape,
        Action<TextBlock, TextBlock, QuotaMeter?, TileDescription>? update
    )
    {
        var content = new CaptionedTile(
            d,
            shape is MetricShape.Tasks or MetricShape.CaptionSpacing
        );
        var face = content.Face;
        var value = content.Value;
        var caption = content.Caption;
        QuotaMeter? progress = null;
        face.Children.Add(value);
        if (shape == MetricShape.Tasks)
            progress = content.AddProgress(d.Width - 28, Ui.MetricAccent);
        var tile = tiles.Tile(content.Body, d.Name, action, d.Width);
        var description = new TileDescription(tile);
        return (tile, update == null ? null : () => update(value, caption, progress, description));
    }
}
