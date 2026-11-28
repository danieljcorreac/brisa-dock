using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class MotionTests
{
    [Fact]
    public void An_unchanged_meter_value_does_nothing() =>
        Assert.Equal(MeterChange.None, MeterMotion.Decide(40, 40, 40, 200, false));

    [Fact]
    public void A_visible_meter_change_animates() =>
        Assert.Equal(MeterChange.Animate, MeterMotion.Decide(40, 40, 60, 200, false));

    [Fact]
    public void Reduced_motion_snaps_meter_changes() =>
        Assert.Equal(MeterChange.Snap, MeterMotion.Decide(40, 40, 60, 200, true));

    [Fact]
    public void A_meter_that_cannot_animate_snaps() =>
        Assert.Equal(
            MeterChange.Snap,
            MeterMotion.Decide(40, 40, 60, 200, false, canAnimate: false)
        );

    [Fact]
    public void A_meter_without_layout_snaps() =>
        Assert.Equal(MeterChange.Snap, MeterMotion.Decide(40, 40, 60, 0, false));

    [Theory]
    [InlineData(40.0, 40.4, 1000.0)]
    [InlineData(40.0, 40.8, 100.0)]
    public void Changes_below_the_visible_threshold_snap(
        double displayed,
        double next,
        double length
    ) =>
        Assert.Equal(
            MeterChange.Snap,
            MeterMotion.Decide(displayed, displayed, next, length, false)
        );

    [Fact]
    public void The_threshold_is_measured_from_the_displayed_value()
    {
        // Mid-animation the bar shows 50 while it targets 60; 50.2 is too close to animate.
        Assert.Equal(MeterChange.Snap, MeterMotion.Decide(50, 60, 50.2, 300, false));
    }

    [Theory]
    [InlineData(33.6, 34.4)]
    [InlineData(99.6, 100.0)]
    public void A_ring_ignores_changes_within_the_same_whole_percent(double target, double next) =>
        Assert.Equal(MeterChange.None, MeterMotion.Ring(target, next, false));

    [Fact]
    public void A_ring_animates_when_the_whole_percent_changes() =>
        Assert.Equal(MeterChange.Animate, MeterMotion.Ring(33.4, 34.6, false));

    [Fact]
    public void A_ring_snaps_under_reduced_motion() =>
        Assert.Equal(MeterChange.Snap, MeterMotion.Ring(10, 90, true));

    [Theory]
    [InlineData(-4.0, 0)]
    [InlineData(double.NaN, 0)]
    [InlineData(34.5, 35)]
    [InlineData(140.0, 100)]
    public void Whole_percentages_are_clamped_and_rounded(double percent, int expected) =>
        Assert.Equal(expected, MeterMotion.Whole(percent));

    [Theory]
    [InlineData(DockTileKind.Icon, false, false, 1.0)]
    [InlineData(DockTileKind.Icon, true, false, 1.18)]
    [InlineData(DockTileKind.Content, true, false, 1.025)]
    [InlineData(DockTileKind.Content, false, true, .97)]
    public void Tile_scale_follows_kind_and_pointer_state(
        DockTileKind kind,
        bool hovered,
        bool pressed,
        double expected
    ) => Assert.Equal(expected, DockTileMotion.Scale(kind, 1.18, hovered, pressed), 6);

    [Fact]
    public void Press_feedback_composes_with_icon_magnification() =>
        Assert.Equal(
            1.18 * .97,
            DockTileMotion.Scale(DockTileKind.Icon, 1.18, hovered: true, pressed: true),
            6
        );
}
