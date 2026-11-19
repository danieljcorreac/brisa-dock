using System.Globalization;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed class SimpleWidget(
    IDockHost host,
    WidgetDefinition definition,
    Action open,
    Func<DateTimeOffset, SimpleWidget.Face> read,
    bool glyph = false,
    bool meter = false,
    bool clock = false
) : IDockWidget
{
    public readonly record struct Face(
        string Value,
        string Caption,
        double FontSize = 18,
        double Percent = 0
    );

    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    TextBlock? value,
        caption;
    QuotaMeter? progress;
    Face? previous;

    public string Id => definition.Id;

    public TimeSpan TickInterval =>
        meter ? TimeSpan.FromSeconds(30)
        : glyph ? TimeSpan.FromMinutes(1)
        : clock || Id == WidgetIds.WorldTime ? TimeSpan.FromSeconds(1)
        : TimeSpan.FromSeconds(2);

    public void Deactivate() => Dispose();

    public FrameworkElement BuildTile(Action openPanel)
    {
        previous = null;
        var stack = Ui.Stack(2);
        stack.Width = definition.Width - 12;
        stack.HorizontalAlignment = HorizontalAlignment.Center;
        var face = new Grid { Height = 34, HorizontalAlignment = HorizontalAlignment.Stretch };
        value = Ui.Text("", 18, bold: true);
        value.TextAlignment = TextAlignment.Center;
        value.TextWrapping = TextWrapping.NoWrap;
        value.HorizontalAlignment = HorizontalAlignment.Center;
        face.Children.Add(glyph ? Ui.Glyph(definition.Glyph, 23) : value);
        if (meter)
        {
            progress = new QuotaMeter(0, 3, Ink)
            {
                Width = definition.Width - 24,
                VerticalAlignment = VerticalAlignment.Bottom,
                HorizontalAlignment = HorizontalAlignment.Center,
            };
            face.Children.Add(progress);
        }
        caption = Ui.Text(definition.Name.ToUpperInvariant(), 10, Ui.MutedColor);
        if (clock)
            caption.CharacterSpacing = 100;
        caption.Height = 14;
        caption.TextWrapping = TextWrapping.NoWrap;
        caption.TextAlignment = TextAlignment.Center;
        caption.HorizontalAlignment = HorizontalAlignment.Center;
        caption.MaxWidth = definition.Width - 12;
        caption.TextTrimming = TextTrimming.CharacterEllipsis;
        stack.Children.Add(face);
        stack.Children.Add(caption);
        return host.Tile(stack, definition.Name, openPanel, definition.Width);
    }

    static string Ink => Ui.Light ? "#467C6C" : "#B8E5D4";

    public void Tick(DateTimeOffset now)
    {
        if (value == null || caption == null)
            return;
        var next = read(now);
        if (previous == next)
            return;
        if (previous?.Value != next.Value)
            value.Text = next.Value;
        if (previous?.FontSize != next.FontSize)
            value.FontSize = next.FontSize;
        if (previous?.Caption != next.Caption)
            caption.Text = next.Caption;
        if (previous?.Percent != next.Percent)
            progress?.Set(next.Percent, Ink);
        previous = next;
    }

    public void OpenPanel() => open();

    public void Dispose()
    {
        value = null;
        caption = null;
        progress = null;
    }

    public static Face Clock(DockSettings settings, DateTimeOffset now) =>
        new(
            TimeText(settings, now),
            now.ToString("ddd d MMM", Spanish).ToUpperInvariant(),
            settings.Clock12Hour && settings.ClockSeconds ? 13 : 16
        );

    static string TimeText(DockSettings settings, DateTimeOffset now) =>
        now.ToString(
            settings.Clock12Hour
                ? (settings.ClockSeconds ? "hh:mm:ss tt" : "hh:mm tt")
                : (settings.ClockSeconds ? "HH:mm:ss" : "HH:mm")
        );

    public static Face Date(DateTimeOffset now) =>
        new(
            now.ToString("d MMM yyyy", Spanish),
            now.ToString("dddd", Spanish).ToUpperInvariant(),
            13
        );

    public static Face DayNumber(DateTimeOffset now) =>
        new(now.Day.ToString(), now.ToString("MMM", Spanish).ToUpperInvariant(), 24);

    public static Face WorldTime(DockSettings settings, DateTimeOffset world) =>
        new(
            TimeText(settings, world),
            "UTC"
                + (world.Offset < TimeSpan.Zero ? "−" : "+")
                + world.Offset.Duration().ToString(@"hh\:mm"),
            settings.ClockSeconds ? 13 : 16
        );

    public static Face Progress(double percent, string caption) =>
        new($"{percent:0.0}%", caption, Percent: percent);
}
