using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.UI;

namespace Brisa.WinUI;

internal static partial class Ui
{
    [System.Text.RegularExpressions.GeneratedRegex(
        @"\b(chatgpt|claude|codex|cpu|ram|ia|windows|brisa|open-meteo)\b"
    )]
    private static partial System.Text.RegularExpressions.Regex ContextNamePattern();

    public const double DockTileHeight = 64;

    /// <summary>The culture for Spanish UI text: dates, month names and decimal commas.</summary>
    public static readonly System.Globalization.CultureInfo Spanish =
        System.Globalization.CultureInfo.GetCultureInfo("es-ES");

    public static bool HighContrast { get; set; }

    internal static Brisa.Core.DockPalette Palette => new(Light, Midnight, Translucent);

    public static string MetricAccent => Palette.MetricAccent;
    public static string ValidationInk => Palette.ValidationInk;

    enum ContrastRole
    {
        Text,
        Background,
        Highlight,
        HighlightText,
        Border,
        Ink,
        Track,
        MeterTrack,
        MeterTrackEdge,
    }

    static readonly List<(
        WeakReference<SolidColorBrush> Brush,
        string Original,
        ContrastRole Role,
        bool CreatedInContrast
    )> contrastBrushes = [];

    static string ContrastColor(ContrastRole role) =>
        role switch
        {
            ContrastRole.Background => ContrastColors.Background,
            ContrastRole.Highlight or ContrastRole.Ink => ContrastColors.Highlight,
            ContrastRole.Track => ContrastColors.GrayText,
            ContrastRole.HighlightText => ContrastColors.HighlightText,
            ContrastRole.MeterTrack => SystemColor(
                Brisa.Core.MeterContrast.For(Brisa.Core.MeterPart.Track)
            ),
            ContrastRole.MeterTrackEdge => SystemColor(
                Brisa.Core.MeterContrast.For(Brisa.Core.MeterPart.TrackEdge)
            ),
            _ => ContrastColors.Foreground,
        };

    static string SystemColor(Brisa.Core.SystemColorRole role) =>
        role switch
        {
            Brisa.Core.SystemColorRole.Window => ContrastColors.Background,
            Brisa.Core.SystemColorRole.Highlight => ContrastColors.Highlight,
            Brisa.Core.SystemColorRole.HighlightText => ContrastColors.HighlightText,
            Brisa.Core.SystemColorRole.GrayText => ContrastColors.GrayText,
            _ => ContrastColors.Foreground,
        };

    static SolidColorBrush Adaptive(string original, ContrastRole role)
    {
        var brush = Brush(HighContrast ? ContrastColor(role) : original);
        if (contrastBrushes.Count > 2048)
            contrastBrushes.RemoveAll(entry => !entry.Brush.TryGetTarget(out _));
        contrastBrushes.Add((new(brush), original, role, HighContrast));
        return brush;
    }

    public static void RefreshContrast()
    {
        contrastBrushes.RemoveAll(entry => !entry.Brush.TryGetTarget(out _));
        foreach (var entry in contrastBrushes)
            if (entry.Brush.TryGetTarget(out var brush))
                brush.Color = Color(
                    HighContrast ? ContrastColor(entry.Role)
                    : !entry.CreatedInContrast
                    || entry.Role
                        is ContrastRole.Ink
                            or ContrastRole.Track
                            or ContrastRole.MeterTrack
                            or ContrastRole.MeterTrackEdge
                        ? entry.Original
                    : entry.Role switch
                    {
                        ContrastRole.Background => Surface,
                        ContrastRole.Highlight => Palette.HighlightFill,
                        ContrastRole.HighlightText => Palette.HighlightText,
                        ContrastRole.Border => Palette.Hairline,
                        _ => TextColor,
                    }
                );
    }

    /// <summary>
    /// Ink of a meter, ring or marker: <paramref name="color"/> in the normal themes and the
    /// system highlight color in high contrast, following later contrast changes.
    /// </summary>
    public static SolidColorBrush MeterInk(string color) => Adaptive(color, ContrastRole.Ink);

    /// <summary>
    /// Quiet guide line (a graph baseline, a grid, a dimmed marker): <paramref name="color"/>
    /// (the shared meter track by default) in the normal themes and the system gray text color
    /// in high contrast. Meter bars and rings use <see cref="MeterTrackFill"/> instead.
    /// </summary>
    public static SolidColorBrush MeterTrack(string? color = null) =>
        Adaptive(color ?? Brisa.Core.DockColors.MeterTrack, ContrastRole.Track);

    /// <summary>
    /// Track of a meter bar or ring: the shared meter track in the normal themes and the window
    /// color in high contrast, where <see cref="MeterTrackEdge"/> outlines it
    /// (<see cref="Brisa.Core.MeterContrast"/>).
    /// </summary>
    public static SolidColorBrush MeterTrackFill() =>
        Adaptive(Brisa.Core.DockColors.MeterTrack, ContrastRole.MeterTrack);

    /// <summary>Outline of a meter track: invisible normally, window text in high contrast.</summary>
    public static SolidColorBrush MeterTrackEdge() =>
        Adaptive(Brisa.Core.DockColors.Transparent, ContrastRole.MeterTrackEdge);

    public static bool Light { get; set; }
    public static bool Midnight { get; set; }
    public static bool Translucent { get; set; } = true;
    public static double TintStrength { get; set; } = .3;
    public static string BaseColor => HighContrast ? ContrastColors.Background : Palette.Background;
    public static bool ReducedMotion { get; set; }

    /// <summary>Whether dock tiles show tooltips (the "Nombres al pasar el puntero" setting).</summary>
    public static bool HoverNames { get; set; } = true;

    public static Color Color(string hex)
    {
        hex = hex.TrimStart('#');
        return hex.Length == 8
            ? Windows.UI.Color.FromArgb(
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16),
                Convert.ToByte(hex[6..8], 16)
            )
            : Windows.UI.Color.FromArgb(
                255,
                Convert.ToByte(hex[..2], 16),
                Convert.ToByte(hex[2..4], 16),
                Convert.ToByte(hex[4..6], 16)
            );
    }

    public static SolidColorBrush Brush(string hex) => new(Color(hex));

    public static string TextColor => HighContrast ? ContrastColors.Foreground : Palette.Text;
    public static string MutedColor => HighContrast ? ContrastColors.Foreground : Palette.Muted;
    public static string Surface => HighContrast ? ContrastColors.Background : Palette.Surface;
    public static string Accent => HighContrast ? ContrastColors.Highlight : Palette.Accent;
    public static string TileSurface => HighContrast ? ContrastColors.Background : Palette.Tile;
    public static string PanelBackground => Translucent ? "#70" + BaseColor[1..] : BaseColor;

    public static TextBlock Text(
        string text,
        double size = 13,
        string? color = null,
        bool bold = false
    ) =>
        new()
        {
            Text = text,
            FontSize = size,
            Foreground = Adaptive(color ?? TextColor, ContrastRole.Text),
            FontWeight = bold
                ? Microsoft.UI.Text.FontWeights.SemiBold
                : Microsoft.UI.Text.FontWeights.Normal,
            VerticalAlignment = VerticalAlignment.Center,
            TextWrapping = TextWrapping.Wrap,
        };

    public static TextBlock Status(double size = 12, string? color = null)
    {
        var text = Text("", size, color ?? MutedColor);
        text.Visibility = Visibility.Collapsed;
        text.RegisterPropertyChangedCallback(TextBlock.TextProperty, (_, _) =>
            text.Visibility = string.IsNullOrWhiteSpace(text.Text)
                ? Visibility.Collapsed
                : Visibility.Visible
        );
        return text;
    }

    public static string Context(string description)
    {
        string value = description.ToLower(Spanish);
        value = ContextNamePattern()
            .Replace(value, m => m.Value switch
                {
                    "chatgpt" => "ChatGPT",
                    "claude" => "Claude",
                    "codex" => "Codex",
                    "cpu" => "CPU",
                    "ram" => "RAM",
                    "ia" => "IA",
                    "windows" => "Windows",
                    "brisa" => "Brisa",
                    _ => "Open-Meteo",
                });
        return value.Length == 0 ? "" : char.ToUpper(value[0]) + value[1..];
    }

    public static string Count(int count, string singular, string plural) =>
        $"{count} {(count == 1 ? singular : plural)}";

    public static FontIcon Glyph(string code, double size = 22, string? color = null) =>
        new()
        {
            Glyph = code,
            FontFamily = new FontFamily("Segoe Fluent Icons"),
            FontSize = size,
            Foreground = Adaptive(color ?? TextColor, ContrastRole.Text),
        };

    public static StackPanel Stack(double spacing = 8, bool horizontal = false) =>
        new()
        {
            Spacing = spacing,
            Orientation = horizontal ? Orientation.Horizontal : Orientation.Vertical,
        };

    public static Button Button(object content, string name, Action action, bool accent = false)
    {
        var button = CreateButton(content, name, accent);
        button.Click += (_, _) => ((App)Application.Current).RunUiAction(action);
        return button;
    }

    public static Button ButtonAsync(
        object content,
        string name,
        Func<Task> action,
        bool accent = false
    )
    {
        var button = CreateButton(content, name, accent);
        button.Click += async (_, _) => await ((App)Application.Current).RunUiActionAsync(action);
        return button;
    }

    static Button CreateButton(object content, string name, bool accent)
    {
        string foreground = accent ? Palette.HighlightText : TextColor;
        object display = content is string label
            ? new TextBlock
            {
                Text = label,
                TextWrapping = TextWrapping.Wrap,
                TextAlignment = TextAlignment.Center,
                MaxLines = 3,
                Foreground = Adaptive(
                    foreground,
                    accent ? ContrastRole.HighlightText : ContrastRole.Text
                ),
            }
            : content;
        var button = new Button
        {
            MinWidth = 0,
            Content = display,
            HorizontalContentAlignment =
                content is string ? HorizontalAlignment.Stretch : HorizontalAlignment.Center,
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(14, 11, 14, 11),
            Background = Adaptive(
                accent ? Palette.HighlightFill : Surface,
                accent ? ContrastRole.Highlight : ContrastRole.Background
            ),
            Foreground = Adaptive(
                foreground,
                accent ? ContrastRole.HighlightText : ContrastRole.Text
            ),
            BorderThickness = new Thickness(1),
            BorderBrush = Adaptive(Palette.Hairline, ContrastRole.Border),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        button.IsEnabledChanged += (_, _) => button.Opacity = button.IsEnabled ? 1 : .45;
        button.Loaded += (_, _) =>
        {
            if (ReducedMotion)
                StillBackground(button);
        };
        AutomationProperties.SetName(button, name);
        ToolTipService.SetToolTip(button, name);
        return button;
    }

    /// <summary>
    /// Removes the short brush transition WinUI's control templates use when a background
    /// changes (hover, press, a selected day), so it switches at once under reduced motion.
    /// </summary>
    static void StillBackground(DependencyObject element, int depth = 0)
    {
        switch (element)
        {
            case ContentPresenter presenter:
                presenter.BackgroundTransition = null;
                break;
            case Border border:
                border.BackgroundTransition = null;
                break;
            case Panel panel:
                panel.BackgroundTransition = null;
                break;
        }
        // The transitions sit on the template root and its first layers, not in the content.
        if (depth >= 2)
            return;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            StillBackground(VisualTreeHelper.GetChild(element, i), depth + 1);
    }

    public static Border Card(UIElement child, double padding = 16) =>
        new()
        {
            Child = child,
            Padding = new Thickness(padding),
            CornerRadius = new CornerRadius(16),
            Background = Adaptive(Surface, ContrastRole.Background),
            BorderBrush = Adaptive(Palette.Hairline, ContrastRole.Border),
            BorderThickness = new Thickness(1),
        };

    public static Button Navigation(string title, string detail, string glyph, Action action)
    {
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new());
        row.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        row.Children.Add(
            new Border
            {
                Child = Glyph(glyph, 19, Accent),
                Width = 38,
                Height = 38,
                CornerRadius = new(11),
                Background = Brush(Palette.AccentWash),
            }
        );
        var text = Stack(3);
        text.Children.Add(Text(title, 14, bold: true));
        text.Children.Add(Text(detail, 11, MutedColor));
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        var arrow = Glyph("\uE76C", 11, MutedColor);
        Grid.SetColumn(arrow, 2);
        row.Children.Add(arrow);
        var button = Button(row, title, action);
        button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        ToolTipService.SetToolTip(button, null);
        AutomationProperties.SetHelpText(button, detail);
        return button;
    }

    public static Storyboard Animate(
        DependencyObject target,
        string property,
        double to,
        int milliseconds = 180
    )
    {
        var animation = new DoubleAnimation
        {
            To = to,
            Duration = new Duration(TimeSpan.FromMilliseconds(ReducedMotion ? 0 : milliseconds)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            EnableDependentAnimation = true,
        };
        Storyboard.SetTarget(animation, target);
        Storyboard.SetTargetProperty(animation, property);
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
        return storyboard;
    }

    /// <summary>
    /// Fades <paramref name="element"/> back in after its content changed in place (a track,
    /// a temperature, a mute state). One short animation; nothing under reduced motion or
    /// before the element is loaded, so first renders never animate.
    /// </summary>
    public static void Crossfade(UIElement element, int milliseconds = 140)
    {
        if (ReducedMotion || element is FrameworkElement { IsLoaded: false })
            return;
        var animation = new DoubleAnimation
        {
            From = .2,
            To = 1,
            Duration = new Duration(TimeSpan.FromMilliseconds(milliseconds)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, element);
        Storyboard.SetTargetProperty(animation, "Opacity");
        var storyboard = new Storyboard();
        storyboard.Children.Add(animation);
        storyboard.Begin();
    }

    /// <summary>
    /// Outline of a selected choice: <paramref name="color"/> in the normal themes and the system
    /// highlight color in high contrast.
    /// </summary>
    public static SolidColorBrush SelectedOutline(string color) =>
        Adaptive(color, ContrastRole.Ink);

    /// <summary>
    /// Outline of an unselected choice or card: <paramref name="color"/> in the normal themes and
    /// the system text color in high contrast.
    /// </summary>
    public static SolidColorBrush Outline(string color) => Adaptive(color, ContrastRole.Border);

    /// <summary>A text-role brush that follows high contrast, for foregrounds changed at runtime.</summary>
    public static SolidColorBrush TextBrush(string color) => Adaptive(color, ContrastRole.Text);

    /// <summary>
    /// Fill of a selected item (the accent button fill), the system highlight in high contrast.
    /// </summary>
    public static SolidColorBrush HighlightBrush() =>
        Adaptive(Palette.HighlightFill, ContrastRole.Highlight);

    /// <summary>Text and marks drawn on <see cref="HighlightBrush"/>, highlight text in high contrast.</summary>
    public static SolidColorBrush HighlightTextBrush() =>
        Adaptive(Palette.HighlightText, ContrastRole.HighlightText);

    /// <summary>
    /// Gives <paramref name="target"/> programmatic focus now, or once it is loaded when it was
    /// just added to a rebuilt page, so focus is not lost after an action.
    /// </summary>
    public static void FocusSoon(Control target)
    {
        if (target.Focus(FocusState.Programmatic))
            return;
        if (target.IsLoaded)
        {
            // Just made visible or enabled: try once more after the next layout pass.
            target.DispatcherQueue.TryEnqueue(
                Microsoft.UI.Dispatching.DispatcherQueuePriority.Low,
                () => target.Focus(FocusState.Programmatic)
            );
            return;
        }
        void Loaded(object sender, RoutedEventArgs e)
        {
            target.Loaded -= Loaded;
            target.Focus(FocusState.Programmatic);
        }
        target.Loaded += Loaded;
    }

    /// <summary>
    /// One short scale pulse (1 → <paramref name="to"/> → 1, about 220 ms) to mark a completion.
    /// Never loops; nothing under reduced motion or before the element is loaded.
    /// </summary>
    public static void Pulse(FrameworkElement element, double to = 1.03)
    {
        if (ReducedMotion || !element.IsLoaded)
            return;
        var scale = new ScaleTransform();
        element.RenderTransformOrigin = new Windows.Foundation.Point(.5, .5);
        element.RenderTransform = scale;
        var storyboard = new Storyboard();
        foreach (var axis in new[] { "ScaleX", "ScaleY" })
        {
            var animation = new DoubleAnimation
            {
                From = 1,
                To = to,
                Duration = new Duration(TimeSpan.FromMilliseconds(110)),
                AutoReverse = true,
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(animation, scale);
            Storyboard.SetTargetProperty(animation, axis);
            storyboard.Children.Add(animation);
        }
        storyboard.Begin();
    }

    public static void Enter(FrameworkElement element, double fromY = 7)
    {
        if (ReducedMotion)
            return;
        element.Opacity = 0;
        element.RenderTransform = new TranslateTransform { Y = fromY };
        Animate(element, "Opacity", 1, 150);
        Animate((TranslateTransform)element.RenderTransform, "Y", 0, 190);
    }

    /// <summary>
    /// Slides <paramref name="element"/> in from <paramref name="fromX"/>/<paramref name="fromY"/>
    /// pixels while it fades in, starting after <paramref name="delayMs"/> (for a short stagger).
    /// Nothing under reduced motion.
    /// </summary>
    public static void Slide(
        FrameworkElement element,
        double fromX,
        double fromY,
        int milliseconds = 150,
        int delayMs = 0
    )
    {
        if (ReducedMotion)
            return;
        var shift = new TranslateTransform { X = fromX, Y = fromY };
        element.RenderTransform = shift;
        element.Opacity = 0;
        var storyboard = new Storyboard { BeginTime = TimeSpan.FromMilliseconds(delayMs) };
        void Add(DependencyObject target, string property, double from, double to, int length)
        {
            var animation = new DoubleAnimation
            {
                From = from,
                To = to,
                Duration = new Duration(TimeSpan.FromMilliseconds(length)),
                EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
            };
            Storyboard.SetTarget(animation, target);
            Storyboard.SetTargetProperty(animation, property);
            storyboard.Children.Add(animation);
        }
        Add(element, "Opacity", 0, 1, milliseconds);
        if (fromX != 0)
            Add(shift, "X", fromX, 0, milliseconds + 30);
        if (fromY != 0)
            Add(shift, "Y", fromY, 0, milliseconds + 30);
        storyboard.Begin();
    }
}
