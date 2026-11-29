using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class DockScrollTests
{
    [Theory]
    [InlineData(0, 0, false, false)]
    [InlineData(0, .5, false, false)]
    [InlineData(0, 400, false, true)]
    [InlineData(200, 400, true, true)]
    [InlineData(400, 400, true, false)]
    [InlineData(399.5, 400, true, false)]
    [InlineData(.5, 400, false, true)]
    public void OverflowReportsTheEdgesThatHideTiles(
        double offset,
        double scrollable,
        bool before,
        bool after
    ) => Assert.Equal(new DockOverflow(before, after), DockScroll.Overflow(offset, scrollable));

    [Fact]
    public void OverflowIgnoresNonFiniteValues() =>
        Assert.Equal(new DockOverflow(false, false), DockScroll.Overflow(double.NaN, 400));

    [Theory]
    [InlineData(100, 400, -120, false, 196)]
    [InlineData(100, 400, 120, false, 4)]
    [InlineData(100, 400, 120, true, 196)]
    [InlineData(100, 400, -120, true, 4)]
    [InlineData(100, 400, -30, false, 124)]
    [InlineData(380, 400, -120, false, 400)]
    [InlineData(20, 400, 360, false, 0)]
    public void WheelScrollsHorizontally(
        double offset,
        double scrollable,
        int delta,
        bool horizontal,
        double expected
    ) => Assert.Equal(expected, DockScroll.Wheel(offset, scrollable, delta, horizontal), 6);

    [Fact]
    public void WheelDoesNothingWithoutOverflow() =>
        Assert.Equal(0, DockScroll.Wheel(0, 0, -120, false));

    [Theory]
    [InlineData(800, 150, 650)]
    [InlineData(800, 600, 400)]
    [InlineData(800, 0, 800)]
    [InlineData(800, double.NaN, 800)]
    [InlineData(0, 150, 0)]
    public void PageStepKeepsOneTileInView(double viewport, double tile, double expected) =>
        Assert.Equal(expected, DockScroll.PageStep(viewport, tile));

    [Theory]
    [InlineData(0, 2000, 800, 150, true, 650)]
    [InlineData(650, 2000, 800, 150, false, 0)]
    [InlineData(1700, 2000, 800, 150, true, 2000)]
    [InlineData(300, 2000, 800, 150, false, 0)]
    public void PageMovesWithinTheScrollableRange(
        double offset,
        double scrollable,
        double viewport,
        double tile,
        bool forward,
        double expected
    ) => Assert.Equal(expected, DockScroll.Page(offset, scrollable, viewport, tile, forward));

    [Theory]
    // Already in view: no movement.
    [InlineData(300, 450, 200, 800, 2000, 200)]
    // Hidden after the viewport: its end lands one inset before the right edge.
    [InlineData(1100, 1250, 200, 800, 2000, 486)]
    // Hidden before the viewport: its start lands one inset after the left edge.
    [InlineData(100, 250, 400, 800, 2000, 64)]
    // Near the start of the row: clamped to zero.
    [InlineData(10, 160, 400, 800, 2000, 0)]
    // Near the end of the row: clamped to the scrollable width.
    [InlineData(2700, 2790, 1500, 800, 2000, 2000)]
    // Wider than the viewport: its start is shown.
    [InlineData(1000, 2000, 0, 800, 2000, 1000)]
    // Under the chevron at the right edge: moved clear of it.
    [InlineData(950, 990, 200, 800, 2000, 226)]
    public void RevealBringsATileIntoViewClearOfTheChevrons(
        double start,
        double end,
        double offset,
        double viewport,
        double scrollable,
        double expected
    ) => Assert.Equal(expected, DockScroll.Reveal(start, end, offset, viewport, scrollable));

    [Fact]
    public void RevealKeepsTheOffsetWithoutOverflow() =>
        Assert.Equal(0, DockScroll.Reveal(900, 1000, 0, 800, 0));

    [Theory]
    [InlineData(100, 300, 800, 200d)]
    [InlineData(-100, 100, 800, 50d)]
    [InlineData(700, 900, 800, 750d)]
    [InlineData(-300, -100, 800, null)]
    [InlineData(900, 1000, 800, null)]
    public void VisibleCenterAnchorsToTheVisiblePart(
        double start,
        double end,
        double viewport,
        double? expected
    ) => Assert.Equal(expected, DockScroll.VisibleCenter(start, end, viewport));
}
