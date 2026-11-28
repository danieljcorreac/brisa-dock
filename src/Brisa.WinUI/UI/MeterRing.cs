using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace Brisa.WinUI;

/// <summary>
/// Circular percentage meter with a track, modelled on <see cref="QuotaMeter"/>. It shows whole
/// percentages and animates from the displayed value only when the whole percentage changes
/// (<see cref="MeterMotion.Ring"/>); reduced motion and unloaded rings snap. Track and ink follow
/// high contrast through <see cref="Ui.MeterTrackFill"/>, <see cref="Ui.MeterTrackEdge"/> and
/// <see cref="Ui.MeterInk"/>.
/// </summary>
internal sealed class MeterRing : Grid
{
    readonly Path arc;
    readonly PathFigure figure;
    readonly ArcSegment segment;
    readonly double center;
    readonly double radius;
    string? color;
    double displayed;
    double goal;
    double from;
    long started;
    bool animating;

    public MeterRing(double size, double thickness, string ink)
    {
        Width = size;
        Height = size;
        center = size / 2;
        radius = (size - thickness) / 2;
        AutomationProperties.SetAccessibilityView(
            this,
            Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw
        );
        Children.Add(
            new Ellipse
            {
                Width = size,
                Height = size,
                Stroke = Ui.MeterTrackFill(),
                StrokeThickness = thickness,
            }
        );
        // Outer and inner edges of the track: invisible in the normal themes, its outline in
        // high contrast, so an empty ring never reads as a full one.
        foreach (double edge in new[] { size, size - 2 * thickness })
            if (edge > 2)
                Children.Add(
                    new Ellipse
                    {
                        Width = edge,
                        Height = edge,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        VerticalAlignment = VerticalAlignment.Center,
                        Stroke = Ui.MeterTrackEdge(),
                        StrokeThickness = 1,
                    }
                );
        segment = new ArcSegment
        {
            Size = new Size(radius, radius),
            SweepDirection = SweepDirection.Clockwise,
        };
        figure = new PathFigure { StartPoint = new Point(center, center - radius) };
        figure.Segments.Add(segment);
        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        arc = new Path
        {
            Data = geometry,
            StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
        };
        Children.Add(arc);
        SetInk(ink);
        Draw(0);
        Unloaded += (_, _) => Snap();
    }

    /// <summary>Whole percentage the ring represents.</summary>
    public int Value { get; private set; }

    /// <summary>Shows <paramref name="percent"/>, rounded to a whole percentage.</summary>
    public void Set(double percent, string? ink = null)
    {
        if (ink != null)
            SetInk(ink);
        var change = MeterMotion.Ring(Value, percent, Ui.ReducedMotion, IsLoaded);
        if (change == MeterChange.None)
            return;
        Value = MeterMotion.Whole(percent);
        goal = Value;
        if (change == MeterChange.Snap)
        {
            Snap();
            return;
        }
        from = displayed;
        started = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!animating)
        {
            animating = true;
            CompositionTarget.Rendering += Frame;
        }
    }

    /// <summary>
    /// Shows <paramref name="percent"/> exactly, for large rings whose whole-percent steps would be
    /// visible jumps. Snaps by default (per-second readings never animate); with
    /// <paramref name="animate"/> it eases from the displayed value, unless motion is reduced or
    /// the ring is not loaded.
    /// </summary>
    public void SetExact(double percent, string? ink = null, bool animate = false)
    {
        if (ink != null)
            SetInk(ink);
        double next = double.IsFinite(percent) ? Math.Clamp(percent, 0, 100) : 0;
        Value = MeterMotion.Whole(next);
        if (next == goal && !animating)
            return;
        goal = next;
        if (!animate || Ui.ReducedMotion || !IsLoaded)
        {
            Snap();
            return;
        }
        from = displayed;
        started = System.Diagnostics.Stopwatch.GetTimestamp();
        if (!animating)
        {
            animating = true;
            CompositionTarget.Rendering += Frame;
        }
    }

    void SetInk(string ink)
    {
        if (color == ink)
            return;
        color = ink;
        arc.Stroke = Ui.MeterInk(ink);
    }

    void Frame(object? sender, object e)
    {
        double t = Math.Clamp(
            System.Diagnostics.Stopwatch.GetElapsedTime(started).TotalMilliseconds
                / MeterMotion.DurationMs,
            0,
            1
        );
        double eased = 1 - Math.Pow(1 - t, 3);
        Draw(from + (goal - from) * eased);
        if (t >= 1)
            Stop();
    }

    void Snap()
    {
        Stop();
        Draw(goal);
    }

    void Stop()
    {
        if (!animating)
            return;
        animating = false;
        CompositionTarget.Rendering -= Frame;
    }

    void Draw(double percent)
    {
        displayed = percent;
        if (percent <= 0)
        {
            arc.Visibility = Visibility.Collapsed;
            return;
        }
        arc.Visibility = Visibility.Visible;
        // An arc cannot close on its start point; stop just short of a full circle.
        double angle = Math.Min(percent, 99.9) * 3.6 * Math.PI / 180;
        segment.Point = new Point(
            center + radius * Math.Sin(angle),
            center - radius * Math.Cos(angle)
        );
        segment.IsLargeArc = percent > 50;
    }
}
