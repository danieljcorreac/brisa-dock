using System.Diagnostics;
using System.Globalization;
using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.System;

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
        Ring,
        Battery,
        Storage,
        Network,
        RecycleBin,
        Sound,
    }

    internal static (FrameworkElement Tile, Action? Update) BuildMetricTile(
        IDockTiles tiles,
        WidgetDefinition d,
        Action action,
        MetricShape shape,
        Action<
            TextBlock,
            TextBlock,
            QuotaMeter?,
            Polyline?,
            MeterRing?,
            long?,
            TileDescription
        >? update
    )
    {
        var content = new CaptionedTile(
            d,
            shape
                is MetricShape.Battery
                    or MetricShape.Sound
                    or MetricShape.Tasks
                    or MetricShape.CaptionSpacing
        );
        var face = content.Face;
        var value = content.Value;
        var caption = content.Caption;
        QuotaMeter? progress = null;
        Polyline? graph = null;
        MeterRing? ring = null;
        if (shape is MetricShape.RecycleBin or MetricShape.Sound)
        {
            var glyph = Ui.Glyph(d.Glyph, 23);
            if (shape == MetricShape.Sound)
                glyph.HorizontalAlignment = HorizontalAlignment.Center;
            face.Children.Add(glyph);
        }
        else if (shape == MetricShape.Ring)
            ring = content.AddRing(Ui.MetricAccent);
        else
            face.Children.Add(value);
        if (shape is MetricShape.Storage or MetricShape.Tasks)
            progress = content.AddProgress(
                d.Width - (shape == MetricShape.Tasks ? 28 : 24),
                Ui.MetricAccent
            );
        if (shape == MetricShape.Network)
        {
            graph = new Polyline
            {
                Width = 95,
                Height = 8,
                Stroke = Ui.Brush(Ui.MetricAccent),
                StrokeThickness = 1.3,
            };
            graph.VerticalAlignment = VerticalAlignment.Bottom;
            graph.HorizontalAlignment = HorizontalAlignment.Center;
            face.Children.Add(graph);
        }
        if (shape == MetricShape.Battery)
            progress = content.AddProgress(d.Width - 26, Ui.Accent);
        var bin = shape == MetricShape.RecycleBin ? DesktopUtilities.RecycleBin()?.Items : null;
        var tile = tiles.Tile(content.Body, d.Name, action, d.Width);
        var description = new TileDescription(tile);
        if (shape == MetricShape.Ring)
            tile.Padding = new Thickness(3);
        return (
            tile,
            update == null
                ? null
                : () => update(value, caption, progress, graph, ring, bin, description)
        );
    }
}
