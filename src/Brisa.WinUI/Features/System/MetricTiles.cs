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

public sealed partial class MainWindow
{
    static WidgetDefinition Definition(string id) =>
        WidgetCatalog.Find(id) ?? throw new InvalidOperationException($"Unknown widget '{id}'.");

    enum MetricShape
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

    (FrameworkElement Tile, Action? Update) BuildMetricTile(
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
        var tile = Tile(stack, d.Name, action, d.Width);
        if (shape == MetricShape.Ring)
            tile.Padding = new Thickness(3);
        return (
            tile,
            update == null ? null : () => update(value, caption, progress, graph, ring, bin)
        );
    }

    (FrameworkElement, Action?) BuildSoundTile(Action open) =>
        BuildMetricTile(Definition(WidgetIds.Sound), open, MetricShape.Sound, null);

    (FrameworkElement, Action?) BuildCpuTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Cpu),
            open,
            MetricShape.Ring,
            (value, caption, progress, graph, ring, bin) =>
            {
                value.Text = $"{stats.Cpu:0}%";
                ring!.Value = stats.Cpu;
            }
        );

    (FrameworkElement, Action?) BuildRamTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Ram),
            open,
            MetricShape.Ring,
            (value, caption, progress, graph, ring, bin) =>
            {
                value.Text = $"{stats.MemoryPercent:0}%";
                ring!.Value = stats.MemoryPercent;
            }
        );

    (FrameworkElement, Action?) BuildBatteryTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Battery),
            open,
            MetricShape.Battery,
            (value, caption, progress, graph, ring, bin) =>
            {
                value.Text = stats.Battery is byte b ? $"{b}%" : "—";
                caption.Text =
                    stats.Charging ? "CARGANDO"
                    : stats.Plugged ? "CORRIENTE"
                    : "ENERGÍA";
                progress!.Visibility = stats.Battery.HasValue
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                progress.Set(
                    stats.Battery ?? 0,
                    stats.Battery < 20
                        ? Ui.Light
                            ? "#A53E32"
                            : "#F2A995"
                        : Ui.Accent
                );
            }
        );

    (FrameworkElement, Action?) BuildStorageTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Storage),
            open,
            MetricShape.Storage,
            (value, caption, progress, graph, ring, bin) =>
            {
                var drive = ReadStorage();
                value.Text = drive == null ? "—" : $"{drive.AvailableFreeSpace / 1073741824d:0} GB";
                caption.Text =
                    drive == null ? "SIN UNIDAD" : "LIBRES · " + drive.Name.TrimEnd('\\');
                progress!.Visibility = drive == null ? Visibility.Collapsed : Visibility.Visible;
                progress.Set(
                    drive == null
                        ? 0
                        : (drive.TotalSize - drive.AvailableFreeSpace)
                            * 100d
                            / Math.Max(1, drive.TotalSize),
                    Ui.Light ? "#467C6C" : "#B8E5D4"
                );
            }
        );

    (FrameworkElement, Action?) BuildNetworkTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Network),
            open,
            MetricShape.Network,
            (value, caption, progress, graph, ring, bin) =>
            {
                value.Text = "↓ " + LocalMetrics.Rate(localMetrics.Download);
                value.FontSize = 12;
                caption.Text = "↑ " + LocalMetrics.Rate(localMetrics.Upload);
                if (graph != null)
                {
                    var samples = localMetrics.DownloadHistory.ToArray();
                    double peak = Math.Max(1, samples.DefaultIfEmpty(1).Max());
                    var points = new PointCollection();
                    for (int i = 0; i < samples.Length; i++)
                        points.Add(
                            new Point(
                                i * 95d / Math.Max(1, samples.Length - 1),
                                8 - 7 * samples[i] / peak
                            )
                        );
                    graph.Points = points;
                }
            }
        );

    (FrameworkElement, Action?) BuildRecycleBinTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.RecycleBin),
            open,
            MetricShape.RecycleBin,
            (value, caption, progress, graph, ring, bin) =>
            {
                caption.Text = bin.HasValue
                    ? bin.Value.ToString("N0", CultureInfo.GetCultureInfo("es-ES"))
                    : "PAPELERA";
            }
        );
}
