using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.System;

namespace Brisa.WinUI;

/// <summary>
/// Scrolling of a dock narrower than its tiles: the mouse wheel scrolls it sideways, a chevron
/// at each overflowing end pages it, keyboard focus brings an off-screen tile into view and
/// Home/End reach the first and last tiles. The math lives in Core <see cref="DockScroll"/>.
/// </summary>
public sealed partial class MainWindow
{
    // About one compact tile: a chevron page keeps the tile at the far edge in view.
    const double ScrollPageOverlap = 120;
    const double ScrollFadeWidth = 30;

    Button? scrollBack,
        scrollForward;
    Rectangle? fadeBack,
        fadeForward;
    Grid? dockFrame;
    DockOverflow shownOverflow;
    double? scrollTarget;

    Grid BuildDockFrame()
    {
        var frame = dockFrame = new Grid();
        frame.Children.Add(dockScroll);
        fadeBack = ScrollFade(forward: false);
        fadeForward = ScrollFade(forward: true);
        frame.Children.Add(fadeBack);
        frame.Children.Add(fadeForward);
        // The scroll viewer would otherwise consume the wheel with its own step; handle it on
        // the content first so a notch always moves the dock the same distance.
        dockViewport.PointerWheelChanged += OnDockWheel;
        dockScroll.ViewChanged += (_, e) =>
        {
            if (!e.IsIntermediate)
                scrollTarget = null;
            UpdateDockOverflow();
        };
        dockScroll.SizeChanged += (_, _) => UpdateDockOverflow();
        // The scrollable width follows the content after the scroll viewer arranges it.
        dockViewport.SizeChanged += (_, _) => DispatcherQueue.TryEnqueue(UpdateDockOverflow);
        row.GotFocus += (_, e) =>
        {
            if (
                e.OriginalSource is Control
                {
                    FocusState: FocusState.Keyboard or FocusState.Programmatic,
                } focused
            )
                RevealInDock(focused);
        };
        row.KeyDown += (_, e) =>
        {
            if (editingDock || e.Key is not (VirtualKey.Home or VirtualKey.End))
                return;
            var target =
                e.Key == VirtualKey.Home
                    ? FocusManager.FindFirstFocusableElement(row)
                    : FocusManager.FindLastFocusableElement(row);
            if (target is Control control && control.Focus(FocusState.Keyboard))
                e.Handled = true;
        };
        return frame;
    }

    Rectangle ScrollFade(bool forward)
    {
        var fade = new Rectangle
        {
            Width = ScrollFadeWidth,
            HorizontalAlignment = forward ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        return fade;
    }

    /// <summary>The dock's own surface color, which the edge fades blend into.</summary>
    string DockSurfaceColor() => DockSurfaceColor(Ui.Light ? "#70" : "#88");

    static string DockSurfaceColor(string alpha) =>
        Ui.Translucent ? alpha + Ui.BaseColor[1..] : Ui.BaseColor;

    void PaintScrollFades()
    {
        // Denser than the dock surface: tiles under the fade dissolve into the dock.
        var surface = Ui.Color(DockSurfaceColor("#E0"));
        var clear = Windows.UI.Color.FromArgb(0, surface.R, surface.G, surface.B);
        foreach (var (fade, forward) in new[] { (fadeBack, false), (fadeForward, true) })
            if (fade != null)
                fade.Fill = new LinearGradientBrush
                {
                    StartPoint = new(forward ? 1 : 0, 0),
                    EndPoint = new(forward ? 0 : 1, 0),
                    GradientStops =
                    {
                        new GradientStop { Color = surface, Offset = 0 },
                        new GradientStop { Color = clear, Offset = 1 },
                    },
                };
    }

    Button ScrollChevron(bool forward)
    {
        string name = forward
            ? "Desplazar el dock a la derecha"
            : "Desplazar el dock a la izquierda";
        var button = Ui.Button(Ui.Glyph(forward ? "\uE76C" : "\uE76B", 12), name, () =>
            PageDock(forward)
        );
        button.Width = 24;
        button.Height = 40;
        button.Padding = new Thickness(0);
        button.CornerRadius = new CornerRadius(12);
        // Opaque in the dock's own color, so the chevron reads clearly over the tiles it covers.
        button.Background = Ui.Brush(Ui.BaseColor);
        button.HorizontalAlignment = forward ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Margin = new Thickness(forward ? 0 : 4, 0, forward ? 4 : 0, 0);
        // Keyboard users reach hidden tiles by moving focus (they scroll into view) and with
        // Home/End; the chevrons stay out of the tab order but remain invokable by UI Automation.
        button.IsTabStop = false;
        button.Visibility = Visibility.Collapsed;
        if (!Ui.HoverNames)
            ToolTipService.SetToolTip(button, null);
        return button;
    }

    void PageDock(bool forward) =>
        ScrollDockTo(
            DockScroll.Page(
                scrollTarget ?? dockScroll.HorizontalOffset,
                dockScroll.ScrollableWidth,
                dockScroll.ViewportWidth,
                ScrollPageOverlap * fitScale,
                forward
            )
        );

    void ScrollDockTo(double offset)
    {
        if (Math.Abs(offset - (scrollTarget ?? dockScroll.HorizontalOffset)) < .5)
            return;
        bool instant = Ui.ReducedMotion;
        scrollTarget = instant ? null : offset;
        dockScroll.ChangeView(offset, null, null, instant);
    }

    void OnDockWheel(object sender, PointerRoutedEventArgs e)
    {
        if (dockScroll.ScrollableWidth <= 0 || cancelWidgetDrag != null || draggingPinned)
            return;
        var properties = e.GetCurrentPoint(dockScroll).Properties;
        ScrollDockTo(
            DockScroll.Wheel(
                scrollTarget ?? dockScroll.HorizontalOffset,
                dockScroll.ScrollableWidth,
                properties.MouseWheelDelta,
                properties.IsHorizontalMouseWheel
            )
        );
        e.Handled = true;
    }

    /// <summary>
    /// Horizontal centre, in shell coordinates, that a panel opened from <paramref name="anchor"/>
    /// points at: the centre of the part of the tile that is visible in the scrolled dock.
    /// </summary>
    double DockAnchorX(FrameworkElement anchor)
    {
        var bounds = anchor
            .TransformToVisual(shell)
            .TransformBounds(new Rect(0, 0, anchor.ActualWidth, anchor.ActualHeight));
        double viewport = dockScroll.TransformToVisual(shell).TransformPoint(new Point(0, 0)).X;
        return
            DockScroll.VisibleCenter(
                bounds.Left - viewport,
                bounds.Right - viewport,
                dockScroll.ActualWidth
            )
                is { } center
            ? viewport + center
            : bounds.Left + bounds.Width / 2;
    }

    /// <summary>Scrolls <paramref name="element"/> into view, clear of the chevrons.</summary>
    void RevealInDock(FrameworkElement element)
    {
        if (dockScroll.ScrollableWidth <= 0 || element.XamlRoot == null)
            return;
        try
        {
            var bounds = element
                .TransformToVisual(dockViewport)
                .TransformBounds(new Rect(0, 0, element.ActualWidth, element.ActualHeight));
            ScrollDockTo(
                DockScroll.Reveal(
                    bounds.Left,
                    bounds.Right,
                    scrollTarget ?? dockScroll.HorizontalOffset,
                    dockScroll.ViewportWidth,
                    dockScroll.ScrollableWidth
                )
            );
        }
        catch (ArgumentException) { }
    }

    /// <summary>
    /// Shows a chevron and an edge fade at each end that still hides tiles. In high contrast the
    /// fade is left out and the outlined chevron alone marks the edge.
    /// </summary>
    void UpdateDockOverflow()
    {
        var overflow = DockScroll.Overflow(dockScroll.HorizontalOffset, dockScroll.ScrollableWidth);
        if (overflow == shownOverflow)
            return;
        shownOverflow = overflow;
        ShowScrollEdge(scrollBack, fadeBack, overflow.Before);
        ShowScrollEdge(scrollForward, fadeForward, overflow.After);
    }

    static void ShowScrollEdge(Button? chevron, Rectangle? fade, bool visible, bool animate = true)
    {
        if (chevron == null || fade == null)
            return;
        var next = visible ? Visibility.Visible : Visibility.Collapsed;
        if (chevron.Visibility != next)
        {
            chevron.Visibility = next;
            if (visible && animate)
            {
                chevron.Opacity = 0;
                Ui.Animate(chevron, "Opacity", 1, 140);
            }
        }
        var fadeNext = visible && !Ui.HighContrast ? Visibility.Visible : Visibility.Collapsed;
        if (fade.Visibility != fadeNext)
            fade.Visibility = fadeNext;
    }

    /// <summary>
    /// Rebuilds the chevrons and repaints the fades after a theme, surface or contrast change, so
    /// they take the current colors.
    /// </summary>
    void RefreshScrollAffordances()
    {
        PaintScrollFades();
        if (dockFrame is not { } frame)
            return;
        foreach (var old in new[] { scrollBack, scrollForward })
            if (old != null)
                frame.Children.Remove(old);
        scrollBack = ScrollChevron(forward: false);
        scrollForward = ScrollChevron(forward: true);
        frame.Children.Add(scrollBack);
        frame.Children.Add(scrollForward);
        var overflow = DockScroll.Overflow(dockScroll.HorizontalOffset, dockScroll.ScrollableWidth);
        shownOverflow = overflow;
        ShowScrollEdge(scrollBack, fadeBack, overflow.Before, animate: false);
        ShowScrollEdge(scrollForward, fadeForward, overflow.After, animate: false);
    }
}
