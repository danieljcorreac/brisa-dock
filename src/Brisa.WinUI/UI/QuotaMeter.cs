using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Automation.Provider;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.Foundation;

namespace Brisa.WinUI;

/// <summary>
/// Animate only visible quota changes, starting at the currently displayed percentage. Decisions
/// come from <see cref="MeterMotion"/>: unchanged values do nothing, reduced motion and unloaded
/// meters snap, and changes below about half a percent or one pixel snap.
/// </summary>
internal sealed class QuotaMeter : Grid
{
    readonly ScaleTransform scale = new() { ScaleX = 0, ScaleY = 1 };

    // Square ink: a rounded Border under a small ScaleX (a few percent) is not rendered at all,
    // and fades below about 20 %. The track's rounded corners still shape the ends.
    readonly Border ink = new();
    Storyboard? transition;
    string? color;
    public double Value { get; private set; }

    public QuotaMeter(double value, double height, string foreground)
    {
        Height = height;
        VerticalAlignment = VerticalAlignment.Center;
        Background = Ui.MeterTrackFill();
        CornerRadius = new CornerRadius(2);
        ink.RenderTransform = scale;
        ink.RenderTransformOrigin = new Point(0, .5);
        // Under the ink and without taking space: invisible in the normal themes, the outline
        // of the empty track in high contrast, while the fill stays solid.
        Children.Add(
            new Border
            {
                BorderThickness = new Thickness(1),
                BorderBrush = Ui.MeterTrackEdge(),
                CornerRadius = new CornerRadius(2),
                IsHitTestVisible = false,
            }
        );
        Children.Add(ink);
        Unloaded += (_, _) => SnapToValue();
        Set(value, foreground);
    }

    /// <summary>Shows <paramref name="value"/>, animating it when the change is visible.</summary>
    public void Set(double value, string foreground) => Set(value, foreground, animate: true);

    /// <summary>
    /// Shows <paramref name="value"/>; pass <paramref name="animate"/> false for per-second
    /// readings or restored values that should appear without motion.
    /// </summary>
    public void Set(double value, string foreground, bool animate)
    {
        value = double.IsFinite(value) ? Math.Clamp(value, 0, 100) : 0;
        double previous = Value;
        var change = MeterMotion.Decide(
            scale.ScaleX * 100,
            previous,
            value,
            ActualWidth,
            Ui.ReducedMotion,
            animate && IsLoaded
        );
        if (change != MeterChange.None)
        {
            Value = value;
            if (change == MeterChange.Snap)
                SnapToValue();
            else
                AnimateFrom(scale.ScaleX);
            if (FrameworkElementAutomationPeer.FromElement(this) is QuotaMeterPeer peer)
                peer.Notify(previous, value);
        }
        if (color != foreground)
        {
            color = foreground;
            ink.Background = Ui.MeterInk(foreground);
        }
    }

    void AnimateFrom(double visible)
    {
        transition?.Stop();
        scale.ScaleX = visible;
        var storyboard = new Storyboard();
        var animation = new DoubleAnimation
        {
            From = visible,
            To = Value / 100,
            Duration = new Duration(TimeSpan.FromMilliseconds(MeterMotion.DurationMs)),
            EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
        };
        Storyboard.SetTarget(animation, scale);
        Storyboard.SetTargetProperty(animation, "ScaleX");
        storyboard.Children.Add(animation);
        transition = storyboard;
        storyboard.Completed += (_, _) =>
        {
            if (ReferenceEquals(transition, storyboard))
                SnapToValue();
        };
        storyboard.Begin();
    }

    void SnapToValue()
    {
        var active = transition;
        transition = null;
        active?.Stop();
        scale.ScaleX = Value / 100;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new QuotaMeterPeer(this);

    sealed class QuotaMeterPeer(QuotaMeter owner)
        : FrameworkElementAutomationPeer(owner),
            IRangeValueProvider
    {
        protected override string GetClassNameCore() => "QuotaMeter";

        protected override AutomationControlType GetAutomationControlTypeCore() =>
            AutomationControlType.ProgressBar;

        protected override object GetPatternCore(PatternInterface patternInterface) =>
            patternInterface == PatternInterface.RangeValue
                ? this
                : base.GetPatternCore(patternInterface);

        public void Notify(double oldValue, double newValue) =>
            RaisePropertyChangedEvent(
                RangeValuePatternIdentifiers.ValueProperty,
                oldValue,
                newValue
            );

        public bool IsReadOnly => true;
        public double Value => owner.Value;
        public double Minimum => 0;
        public double Maximum => 100;
        public double SmallChange => 0;
        public double LargeChange => 0;

        public void SetValue(double value) =>
            throw new InvalidOperationException("La cuota es de sólo lectura.");
    }
}
