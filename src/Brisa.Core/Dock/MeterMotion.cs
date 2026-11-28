namespace Brisa.Core;

/// <summary>What a meter does with a new value.</summary>
public enum MeterChange
{
    /// <summary>The value is unchanged: write nothing and keep any running animation.</summary>
    None,

    /// <summary>Show the new value immediately.</summary>
    Snap,

    /// <summary>Animate from the displayed value to the new value.</summary>
    Animate,
}

/// <summary>
/// Motion decisions shared by <c>QuotaMeter</c> and the tile ring. Unchanged values never
/// animate, reduced motion and unloaded controls snap, and changes too small to see snap
/// instead of starting a storyboard.
/// </summary>
public static class MeterMotion
{
    /// <summary>Changes below this many percentage points snap.</summary>
    public const double MinimumPercent = .5;

    /// <summary>Changes that move the ink by less than this many pixels snap.</summary>
    public const double MinimumPixels = 1;

    /// <summary>Animation length for meters and rings, in milliseconds.</summary>
    public const int DurationMs = 220;

    /// <param name="displayed">Percentage currently on screen (mid-animation if one runs).</param>
    /// <param name="target">Percentage the meter currently represents.</param>
    /// <param name="next">New percentage.</param>
    /// <param name="length">Length of the full meter in pixels; 0 or less when not laid out.</param>
    /// <param name="reducedMotion">Whether reduced motion is in effect.</param>
    /// <param name="canAnimate">False when the control is not loaded or the caller asked to snap.</param>
    public static MeterChange Decide(
        double displayed,
        double target,
        double next,
        double length,
        bool reducedMotion,
        bool canAnimate = true
    )
    {
        if (next == target)
            return MeterChange.None;
        if (reducedMotion || !canAnimate || !(length > 0))
            return MeterChange.Snap;
        double delta = Math.Abs(next - displayed);
        return delta < MinimumPercent || delta * length / 100 < MinimumPixels
            ? MeterChange.Snap
            : MeterChange.Animate;
    }

    /// <summary>
    /// Ring decision: a ring shows whole percentages, so it changes only when the rounded
    /// percentage changes, and then animates unless motion is reduced or it cannot animate.
    /// </summary>
    public static MeterChange Ring(
        double target,
        double next,
        bool reducedMotion,
        bool canAnimate = true
    ) =>
        Whole(next) == Whole(target) ? MeterChange.None
        : reducedMotion || !canAnimate ? MeterChange.Snap
        : MeterChange.Animate;

    /// <summary>Clamps to 0-100 and rounds to the whole percentage a ring displays.</summary>
    public static int Whole(double percent) =>
        double.IsFinite(percent)
            ? (int)Math.Round(Math.Clamp(percent, 0, 100), MidpointRounding.AwayFromZero)
            : 0;
}
