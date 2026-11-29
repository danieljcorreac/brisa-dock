namespace Brisa.Core;

/// <summary>Which ends of an overflowing dock have more content to scroll to.</summary>
public readonly record struct DockOverflow(bool Before, bool After);

/// <summary>
/// Horizontal scrolling of a dock wider than its window: where a wheel notch, a chevron page or
/// a focused tile moves the view, and which edges still hide tiles. Offsets and widths share
/// the scroll viewer's units; every result stays within 0 and the scrollable width.
/// </summary>
public static class DockScroll
{
    /// <summary>Offsets closer than this to an end count as that end.</summary>
    public const double EdgeTolerance = 1;

    /// <summary>Distance scrolled by one standard wheel notch (120 units of delta).</summary>
    public const double WheelNotch = 96;

    /// <summary>Space kept between a revealed tile and the viewport edge (the chevron area).</summary>
    public const double RevealInset = 36;

    public static DockOverflow Overflow(double offset, double scrollable)
    {
        if (!double.IsFinite(offset) || !double.IsFinite(scrollable) || scrollable <= EdgeTolerance)
            return new(false, false);
        return new(offset > EdgeTolerance, offset < scrollable - EdgeTolerance);
    }

    /// <summary>
    /// Offset after a wheel event. A vertical wheel scrolls the dock horizontally: rolling down
    /// (negative delta) moves right, as a horizontal wheel tilted right (positive delta) does.
    /// </summary>
    public static double Wheel(double offset, double scrollable, int delta, bool horizontal)
    {
        if (!double.IsFinite(offset) || !double.IsFinite(scrollable) || scrollable <= 0)
            return 0;
        double distance = delta / 120d * WheelNotch;
        return Clamp(offset + (horizontal ? distance : -distance), scrollable);
    }

    /// <summary>
    /// Distance of one chevron page: about one viewport minus one tile, so the tile that was at
    /// the far edge stays in view. Never less than half a viewport.
    /// </summary>
    public static double PageStep(double viewport, double tile)
    {
        if (!double.IsFinite(viewport) || viewport <= 0)
            return 0;
        double overlap = double.IsFinite(tile) && tile > 0 ? tile : 0;
        return Math.Max(viewport - overlap, viewport / 2);
    }

    public static double Page(
        double offset,
        double scrollable,
        double viewport,
        double tile,
        bool forward
    )
    {
        if (!double.IsFinite(offset) || !double.IsFinite(scrollable) || scrollable <= 0)
            return 0;
        double step = PageStep(viewport, tile);
        return Clamp(offset + (forward ? step : -step), scrollable);
    }

    /// <summary>
    /// Offset that shows the item spanning <paramref name="start"/> to <paramref name="end"/>
    /// (content coordinates) with <paramref name="inset"/> to spare at the near edge; the
    /// current offset when it is already in view. An item wider than the viewport aligns its
    /// start.
    /// </summary>
    public static double Reveal(
        double start,
        double end,
        double offset,
        double viewport,
        double scrollable,
        double inset = RevealInset
    )
    {
        if (
            !double.IsFinite(start)
            || !double.IsFinite(end)
            || !double.IsFinite(offset)
            || !double.IsFinite(viewport)
            || !double.IsFinite(scrollable)
            || viewport <= 0
            || scrollable <= 0
        )
            return double.IsFinite(offset) ? Clamp(offset, Math.Max(0, scrollable)) : 0;
        inset = Math.Clamp(inset, 0, Math.Max(0, (viewport - (end - start)) / 2));
        double next = offset;
        if (end - start > viewport - inset * 2 || start < offset + inset)
            next = start - inset;
        else if (end > offset + viewport - inset)
            next = end - viewport + inset;
        return Clamp(next, scrollable);
    }

    /// <summary>
    /// Horizontal centre of the visible part of an item (viewport coordinates), for anchoring a
    /// panel to a tile that is partly scrolled out of view. Null when none of it is visible.
    /// </summary>
    public static double? VisibleCenter(double start, double end, double viewport)
    {
        if (!double.IsFinite(start) || !double.IsFinite(end) || !double.IsFinite(viewport))
            return null;
        double left = Math.Max(start, 0);
        double right = Math.Min(end, viewport);
        return right <= left ? null : (left + right) / 2;
    }

    static double Clamp(double value, double scrollable) => Math.Clamp(value, 0, scrollable);
}
