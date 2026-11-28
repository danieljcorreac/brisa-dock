using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed class SystemWidget(IDockTiles tiles, SystemStats stats, Action open) : IDockWidget
{
    TextBlock? cpu,
        ram;
    TileDescription? description;
    string? shownCpu,
        shownRam;

    public string Id => WidgetIds.System;

    public void Deactivate() => Dispose();

    public FrameworkElement BuildTile(Action openPanel)
    {
        var columns = new Grid { Width = 100, ColumnSpacing = 8 };
        columns.ColumnDefinitions.Add(new());
        columns.ColumnDefinitions.Add(new());
        TextBlock Add(string label, int column)
        {
            var stack = Ui.Stack(2);
            var value = Ui.Text("", 18, bold: true);
            value.TextAlignment = TextAlignment.Center;
            value.HorizontalAlignment = HorizontalAlignment.Center;
            var face = new Grid { Height = 34 };
            face.Children.Add(value);
            stack.Children.Add(face);
            var caption = Ui.Text(label, 10, Ui.MutedColor);
            caption.CharacterSpacing = 100;
            caption.Height = 14;
            caption.TextAlignment = TextAlignment.Center;
            caption.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(caption);
            Grid.SetColumn(stack, column);
            columns.Children.Add(stack);
            return value;
        }
        cpu = Add("CPU", 0);
        ram = Add("RAM", 1);
        var tile = tiles.Tile(columns, "Sistema", openPanel, 112);
        description = new TileDescription(tile);
        shownCpu = shownRam = null;
        return tile;
    }

    public void OpenPanel() => open();

    public void Tick(DateTimeOffset now)
    {
        string processor = stats.Cpu is { } load ? $"{MeterMotion.Whole(load)}%" : "—";
        string memory = stats.TotalGb > 0 ? $"{MeterMotion.Whole(stats.MemoryPercent)}%" : "—";
        // Controls and the description are written only when a shown value changed.
        if (cpu == null || (processor == shownCpu && memory == shownRam))
            return;
        shownCpu = processor;
        shownRam = memory;
        Set(cpu, processor);
        Set(ram, memory);
        description?.Set($"CPU {processor.TrimEnd('%')} %, RAM {memory.TrimEnd('%')} %");
    }

    static void Set(TextBlock? text, string next)
    {
        if (text != null && text.Text != next)
            text.Text = next;
    }

    public void Dispose()
    {
        cpu = null;
        ram = null;
        description = null;
    }
}
