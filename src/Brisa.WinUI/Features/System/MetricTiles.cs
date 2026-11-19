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
        IDockHost host,
        WidgetDefinition d,
        Action action,
        MetricShape shape,
        Action<TextBlock, TextBlock, QuotaMeter?, Polyline?, ProgressRing?, long?>? update
    )
    {
        var stack = Ui.Stack(2);
        stack.Width = d.Width - 12;
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var face = new Grid { Height = 34 };
        stack.Children.Add(face);
        var value = Ui.Text("", 18, bold: true);
        value.TextWrapping = TextWrapping.NoWrap;
        value.TextAlignment = TextAlignment.Center;
        value.HorizontalAlignment = HorizontalAlignment.Center;
        var caption = Ui.Text(d.Name.ToUpperInvariant(), 10, Ui.MutedColor);
        caption.TextWrapping = TextWrapping.NoWrap;
        caption.Height = 14;
        caption.TextAlignment = TextAlignment.Center;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.MaxWidth = d.Width - 12;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        QuotaMeter? progress = null;
        Polyline? graph = null;
        ProgressRing? ring = null;
        if (shape is MetricShape.RecycleBin or MetricShape.Sound)
        {
            var glyph = Ui.Glyph(d.Glyph, 23);
            if (shape == MetricShape.Sound)
                glyph.HorizontalAlignment = HorizontalAlignment.Center;
            face.Children.Add(glyph);
        }
        else if (shape == MetricShape.Ring)
        {
            var grid = new Grid
            {
                Width = 34,
                Height = 34,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            ring = new ProgressRing
            {
                Width = 34,
                Height = 34,
                IsIndeterminate = false,
                Value = 0,
                Foreground = Ui.Brush(Ui.Light ? "#467C6C" : "#B8E5D4"),
            };
            grid.Children.Add(ring);
            value.FontSize = 11;
            value.HorizontalAlignment = HorizontalAlignment.Center;
            grid.Children.Add(value);
            face.Children.Add(grid);
        }
        else
            face.Children.Add(value);
        stack.Children.Add(caption);
        if (shape is MetricShape.Storage or MetricShape.Tasks)
        {
            progress = new QuotaMeter(0, 3, Ui.Light ? "#467C6C" : "#B8E5D4")
            {
                Width = d.Width - (shape == MetricShape.Tasks ? 28 : 24),
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            face.Children.Add(progress);
        }
        if (shape == MetricShape.Network)
        {
            graph = new Polyline
            {
                Width = 95,
                Height = 8,
                Stroke = Ui.Brush(Ui.Light ? "#467C6C" : "#B8E5D4"),
                StrokeThickness = 1.3,
            };
            graph.VerticalAlignment = VerticalAlignment.Bottom;
            graph.HorizontalAlignment = HorizontalAlignment.Center;
            face.Children.Add(graph);
        }
        if (shape == MetricShape.Battery)
        {
            caption.CharacterSpacing = 100;
            progress = new QuotaMeter(0, 3, Ui.Accent)
            {
                Width = d.Width - 26,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            face.Children.Add(progress);
        }
        var bin = shape == MetricShape.RecycleBin ? DesktopUtilities.RecycleBin()?.Items : null;
        if (shape is MetricShape.Sound or MetricShape.Tasks or MetricShape.CaptionSpacing)
            caption.CharacterSpacing = 100;
        var tile = host.Tile(stack, d.Name, action, d.Width);
        if (shape == MetricShape.Ring)
            tile.Padding = new Thickness(3);
        return (
            tile,
            update == null ? null : () => update(value, caption, progress, graph, ring, bin)
        );
    }
}
