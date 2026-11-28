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
        RecycleBin,
    }

    internal static (FrameworkElement Tile, Action? Update) BuildMetricTile(
        IDockTiles tiles,
        WidgetDefinition d,
        Action action,
        MetricShape shape,
        Action<TextBlock, TextBlock, QuotaMeter?, long?, TileDescription>? update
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
        if (shape == MetricShape.RecycleBin)
            face.Children.Add(Ui.Glyph(d.Glyph, 23));
        else
            face.Children.Add(value);
        if (shape == MetricShape.Tasks)
            progress = content.AddProgress(d.Width - 28, Ui.MetricAccent);
        var bin = shape == MetricShape.RecycleBin ? DesktopUtilities.RecycleBin()?.Items : null;
        var tile = tiles.Tile(content.Body, d.Name, action, d.Width);
        var description = new TileDescription(tile);
        return (
            tile,
            update == null ? null : () => update(value, caption, progress, bin, description)
        );
    }
}
