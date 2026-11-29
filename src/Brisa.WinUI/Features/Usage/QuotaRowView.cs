using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;

namespace Brisa.WinUI;

/// <summary>Colours and glyphs shared by every quota view, from the palette tokens.</summary>
internal static class ProviderPresentation
{
    public const string NearLimitGlyph = "";

    /// <summary>
    /// Meter and warning ink by usage level: green below 60 %, amber from 60 % and red from
    /// 85 % (<see cref="QuotaDisplay.Level"/>); the system highlight in high contrast. The
    /// provider is identified by its logo and name, not by the bar.
    /// </summary>
    public static string Ink(double percent) =>
        Ui.HighContrast ? Ui.Accent : Ui.Palette.QuotaInk(QuotaDisplay.Level(percent));

    /// <summary>
    /// Opacity of a meter: a previous reading keeps its level color but is dimmed, as its
    /// "lectura anterior" label says. High contrast keeps full strength.
    /// </summary>
    public static double MeterOpacity(bool previous) => previous && !Ui.HighContrast ? .45 : 1;

    /// <summary>
    /// Ink of a state label: accent when connected, warning for a previous reading, validation
    /// ink for an error and muted otherwise. The label text and its glyph carry the state too.
    /// </summary>
    public static string StateInk(QuotaDisplayState state) =>
        state switch
        {
            QuotaDisplayState.Current => Ui.Accent,
            QuotaDisplayState.Previous => Ui.Palette.QuotaWarning,
            QuotaDisplayState.Error => Ui.ValidationInk,
            _ => Ui.MutedColor,
        };

    public static string StateGlyph(QuotaDisplayState state) =>
        state switch
        {
            QuotaDisplayState.Current => "",
            QuotaDisplayState.Previous => "",
            QuotaDisplayState.Loading => "",
            QuotaDisplayState.Error => "",
            _ => "",
        };
}

/// <summary>Size variants of <see cref="QuotaRowView"/>.</summary>
internal enum QuotaRowSize
{
    /// <summary>One 13 px line inside a dock tile.</summary>
    Tile,

    /// <summary>Title, large number, meter and reset line inside a panel card.</summary>
    Panel,

    /// <summary>The panel row at a smaller scale, for cards that list two providers.</summary>
    Compact,
}

/// <summary>
/// One quota window: label, meter and percentage, plus the reset line in panels. Values are
/// written only when they change; the meter keeps its own motion rules.
/// </summary>
internal sealed class QuotaRowView
{
    readonly QuotaRowSize size;
    readonly TextBlock label;
    readonly TextBlock number;
    readonly FontIcon warning;
    readonly QuotaMeter meter;
    readonly TextBlock? reset;
    string? ink;
    string? meterName;

    public FrameworkElement Root { get; }

    public QuotaRowView(QuotaRowSize size, QuotaWindow window, string ink)
    {
        this.size = size;
        bool tile = size == QuotaRowSize.Tile;
        bool compact = size == QuotaRowSize.Compact;
        label = Ui.Text(
            "",
            tile ? 10
                : compact ? 13
                : 14,
            tile ? Ui.MutedColor : null,
            bold: !tile
        );
        label.TextWrapping = TextWrapping.NoWrap;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        number = Ui.Text(
            "",
            tile ? 10
                : compact ? 18
                : 23,
            bold: true
        );
        number.TextWrapping = TextWrapping.NoWrap;
        warning = Ui.Glyph(
            ProviderPresentation.NearLimitGlyph,
            tile ? 9
                : compact ? 13
                : 15
        );
        warning.VerticalAlignment = VerticalAlignment.Center;
        warning.Visibility = Visibility.Collapsed;
        meter = new QuotaMeter(window.UsedPercent, tile || compact ? 4 : 6, ink);
        this.ink = ink;
        // Meter ink: the warning colour normally, the system highlight in high contrast.
        warning.Foreground = Ui.MeterInk(ink);
        var value = Ui.Stack(tile ? 2 : 6, true);
        value.HorizontalAlignment = HorizontalAlignment.Right;
        value.VerticalAlignment = VerticalAlignment.Center;
        value.Children.Add(warning);
        value.Children.Add(number);
        if (tile)
        {
            var row = new Grid { Height = 13, ColumnSpacing = 5 };
            row.ColumnDefinitions.Add(new() { Width = new GridLength(43) });
            row.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new() { Width = new GridLength(38) });
            row.Children.Add(label);
            Grid.SetColumn(meter, 1);
            row.Children.Add(meter);
            Grid.SetColumn(value, 2);
            row.Children.Add(value);
            Root = row;
            return;
        }
        var card = Ui.Stack(compact ? 6 : 8);
        var heading = new Grid { ColumnSpacing = 12 };
        heading.ColumnDefinitions.Add(new());
        heading.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        heading.Children.Add(label);
        Grid.SetColumn(value, 1);
        heading.Children.Add(value);
        card.Children.Add(heading);
        card.Children.Add(meter);
        reset = Ui.Text("", 11, Ui.MutedColor);
        card.Children.Add(reset);
        Root = card;
    }

    public void Set(string id, QuotaWindow window, bool previous, DateTimeOffset now)
    {
        bool near = QuotaDisplay.NearLimit(window.UsedPercent);
        string color = ProviderPresentation.Ink(window.UsedPercent);
        string text = UsageText.ShortLabel(window);
        string percent = UsageText.Percent(window.UsedPercent);
        if (label.Text != text)
            label.Text = text;
        if (number.Text != percent)
            number.Text = percent;
        meter.Set(window.UsedPercent, color);
        double opacity = ProviderPresentation.MeterOpacity(previous);
        if (meter.Opacity != opacity)
            meter.Opacity = warning.Opacity = opacity;
        var visibility = near ? Visibility.Visible : Visibility.Collapsed;
        if (warning.Visibility != visibility)
            warning.Visibility = visibility;
        if (ink != color)
        {
            ink = color;
            warning.Foreground = Ui.MeterInk(color);
        }
        if (reset != null)
        {
            string line = UsageText.Reset(window, now);
            if (UsageText.Limit(window.UsedPercent) is { } limit)
                line = limit[..1].ToUpper(Ui.Spanish) + limit[1..] + " · " + line;
            if (reset.Text != line)
                reset.Text = line;
        }
        if (size != QuotaRowSize.Tile)
        {
            string name =
                text
                + ", "
                + window.UsedPercent.ToString("0", Ui.Spanish)
                + " % utilizado"
                + (UsageText.Limit(window.UsedPercent) is { } limit ? ", " + limit : "")
                + (previous ? ", " + UsageText.PreviousReading.ToLower(Ui.Spanish) : "");
            if (meterName != name)
            {
                meterName = name;
                AutomationProperties.SetName(meter, name);
            }
        }
    }
}

/// <summary>
/// The rows of one provider in a tile, panel or aggregate card. Adds and removes rows as the
/// windows change (a new row fades in once, never per tick) and draws hairlines between panel
/// rows.
/// </summary>
internal sealed class QuotaRowList
{
    readonly QuotaRowSize size;
    readonly List<QuotaRowView> rows = [];

    public StackPanel Host { get; }

    public int Count => rows.Count;

    double Gap => size == QuotaRowSize.Compact ? 10 : 14;

    public QuotaRowList(QuotaRowSize size)
    {
        this.size = size;
        Host = Ui.Stack(size == QuotaRowSize.Tile ? 1 : 0);
    }

    public void Update(
        string id,
        IReadOnlyList<QuotaWindow> windows,
        bool previous,
        DateTimeOffset now
    )
    {
        while (rows.Count > windows.Count)
        {
            Host.Children.RemoveAt(Host.Children.Count - 1);
            rows.RemoveAt(rows.Count - 1);
        }
        for (int i = 0; i < windows.Count; i++)
        {
            if (i == rows.Count)
            {
                var row = new QuotaRowView(
                    size,
                    windows[i],
                    ProviderPresentation.Ink(windows[i].UsedPercent)
                );
                FrameworkElement element = row.Root;
                if (size != QuotaRowSize.Tile)
                    element = new Border
                    {
                        Child = row.Root,
                        // A hairline with equal space above and below separates rows.
                        Margin = new Thickness(0, i == 0 ? 0 : Gap, 0, 0),
                        Padding = new Thickness(0, i == 0 ? 0 : Gap, 0, 0),
                        BorderThickness = new Thickness(0, i == 0 ? 0 : 1, 0, 0),
                        BorderBrush = Ui.TextBrush(Ui.Palette.Hairline),
                    };
                bool animate = Host.IsLoaded;
                Host.Children.Add(element);
                rows.Add(row);
                if (animate)
                    Ui.Slide(element, 0, 0, 150);
            }
            rows[i].Set(id, windows[i], previous, now);
        }
    }
}

/// <summary>A state label with its glyph, coloured by state and readable without colour.</summary>
internal sealed class QuotaStateLabel
{
    readonly FontIcon glyph;
    readonly TextBlock text;
    QuotaDisplayState? state;

    public StackPanel Root { get; }

    public QuotaStateLabel(double size = 12)
    {
        glyph = Ui.Glyph("", size);
        glyph.VerticalAlignment = VerticalAlignment.Center;
        text = Ui.Text("", size);
        Root = Ui.Stack(6, true);
        Root.Children.Add(glyph);
        Root.Children.Add(text);
    }

    public void Set(QuotaDisplayState value, string label)
    {
        if (text.Text != label)
            text.Text = label;
        if (state == value)
            return;
        state = value;
        string ink = ProviderPresentation.StateInk(value);
        glyph.Glyph = ProviderPresentation.StateGlyph(value);
        // The glyph follows the system highlight in high contrast; the text stays readable.
        glyph.Foreground = Ui.MeterInk(ink);
        text.Foreground = Ui.TextBrush(ink);
        text.FontWeight = value is QuotaDisplayState.Previous or QuotaDisplayState.Error
            ? Microsoft.UI.Text.FontWeights.SemiBold
            : Microsoft.UI.Text.FontWeights.Normal;
    }
}

/// <summary>
/// A refresh button that says what it is doing: "Comprobando…" while the query runs and
/// "Recién comprobado" for a few seconds afterwards, also when the manual budget skipped
/// the query. Label swaps only; no animation.
/// </summary>
internal sealed class RefreshAction
{
    readonly TextBlock? text;
    readonly DispatcherTimer settle = new() { Interval = TimeSpan.FromSeconds(5) };
    string label;

    public Button Button { get; }
    public bool Running { get; private set; }

    public RefreshAction(string label, string name, Func<Task> refresh, Action changed, bool accent)
    {
        this.label = label;
        Button = Ui.ButtonAsync(
            label,
            name,
            async () =>
            {
                if (Running)
                    return;
                Running = true;
                bool focused = Button!.FocusState != FocusState.Unfocused;
                settle.Stop();
                Show("Comprobando…");
                changed();
                try
                {
                    await refresh();
                }
                finally
                {
                    Running = false;
                    Show("Recién comprobado");
                    settle.Start();
                    changed();
                    // The button may have been disabled while the query ran.
                    if (focused)
                        Ui.FocusSoon(Button);
                }
            },
            accent
        );
        text = Button.Content as TextBlock;
        settle.Tick += (_, _) =>
        {
            settle.Stop();
            if (!Running)
                Show(this.label);
        };
        Button.Unloaded += (_, _) => settle.Stop();
    }

    /// <summary>Changes the resting label (for example "Actualizar" or "Actualizar ambos").</summary>
    public void SetLabel(string value)
    {
        if (label == value)
            return;
        label = value;
        if (!Running && !settle.IsEnabled)
            Show(value);
    }

    void Show(string value)
    {
        if (text != null && text.Text != value)
            text.Text = value;
        AutomationProperties.SetHelpText(Button, value == label ? "" : value);
    }
}

/// <summary>Builds a title with a separate muted run, so the marker never pushes the name out.</summary>
internal static class QuotaTitle
{
    public static (TextBlock Title, Run Marker) Create(string name, double size)
    {
        var title = Ui.Text("", size, bold: true);
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.Inlines.Add(new Run { Text = name });
        var marker = new Run
        {
            Text = "",
            Foreground = Ui.TextBrush(Ui.MutedColor),
            FontWeight = Microsoft.UI.Text.FontWeights.Normal,
        };
        title.Inlines.Add(marker);
        return (title, marker);
    }
}
