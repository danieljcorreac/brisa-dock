using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class WidgetCadenceTests
{
    static readonly TimeSpan Interval = TimeSpan.FromSeconds(1);

    [Fact]
    public void Scheduled_ticks_respect_the_interval()
    {
        var cadence = new WidgetCadence();
        Assert.True(cadence.ShouldTick("clock", TimeSpan.Zero, Interval));
        Assert.False(cadence.ShouldTick("clock", TimeSpan.FromMilliseconds(999), Interval));
        Assert.True(cadence.ShouldTick("clock", Interval, Interval));
    }

    [Fact]
    public void An_explicit_refresh_bypasses_the_interval_without_delaying_scheduled_ticks()
    {
        var cadence = new WidgetCadence();
        Assert.True(cadence.ShouldTick("clock", TimeSpan.Zero, Interval));
        Assert.True(
            cadence.ShouldTick("clock", TimeSpan.FromMilliseconds(500), Interval, immediate: true)
        );
        Assert.True(cadence.ShouldTick("clock", Interval, Interval));
    }

    [Fact]
    public void Rebuilds_reset_the_cadence()
    {
        var cadence = new WidgetCadence();
        Assert.True(cadence.ShouldTick("clock", TimeSpan.Zero, Interval));
        Assert.True(cadence.ShouldTick("date", TimeSpan.Zero, Interval));
        cadence.Reset("clock");
        var next = TimeSpan.FromMilliseconds(10);
        Assert.True(cadence.ShouldTick("clock", next, Interval));
        Assert.False(cadence.ShouldTick("date", next, Interval));
        cadence.Reset();
        Assert.True(cadence.ShouldTick("date", next, Interval));
    }
}
