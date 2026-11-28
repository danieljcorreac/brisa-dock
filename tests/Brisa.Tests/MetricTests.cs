using System.Globalization;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class MetricTests
{
    static readonly TimeSpan T0 = TimeSpan.FromSeconds(100);

    static InterfaceCounters[] Nic(string id, long down, long up) => [new(id, down, up)];

    [Fact]
    public void Network_rate_is_byte_deltas_over_elapsed_time()
    {
        var meter = new NetworkMeter();
        meter.Sample(Nic("eth", 1000, 500), T0);
        Assert.Equal(
            (1000d, 500d),
            meter.Sample(Nic("eth", 3000, 1500), T0 + TimeSpan.FromSeconds(2))
        );
    }

    [Fact]
    public void First_network_sample_has_no_rate()
    {
        var meter = new NetworkMeter();
        Assert.Equal((0d, 0d), meter.Sample(Nic("eth", 1000, 500), T0));
    }

    [Fact]
    public void Reset_counters_do_not_create_negative_rates()
    {
        var meter = new NetworkMeter();
        meter.Sample(Nic("eth", 1000, 500), T0);
        Assert.Equal(0, meter.Sample(Nic("eth", 0, 0), T0 + TimeSpan.FromSeconds(1)).Down);
    }

    [Fact]
    public void A_new_interface_adds_nothing_on_its_first_sample()
    {
        var meter = new NetworkMeter();
        meter.Sample(Nic("eth", 1000, 0), T0);
        var rate = meter.Sample(
            [new("eth", 2000, 0), new("vpn", 50_000_000_000, 0)],
            T0 + TimeSpan.FromSeconds(1)
        );
        Assert.Equal(1000, rate.Down);
    }

    [Fact]
    public void A_new_interface_counts_from_its_second_sample()
    {
        var meter = new NetworkMeter();
        meter.Sample(Nic("eth", 1000, 0), T0);
        meter.Sample([new("eth", 2000, 0), new("vpn", 5000, 0)], T0 + TimeSpan.FromSeconds(1));
        var rate = meter.Sample(
            [new("eth", 3000, 0), new("vpn", 7000, 0)],
            T0 + TimeSpan.FromSeconds(2)
        );
        Assert.Equal(3000, rate.Down);
    }

    [Fact]
    public void A_removed_interface_is_forgotten()
    {
        var meter = new NetworkMeter();
        meter.Sample([new("eth", 1000, 0), new("vpn", 5000, 0)], T0);
        meter.Sample(Nic("eth", 2000, 0), T0 + TimeSpan.FromSeconds(1));
        var rate = meter.Sample(
            [new("eth", 3000, 0), new("vpn", 900_000, 0)],
            T0 + TimeSpan.FromSeconds(2)
        );
        Assert.Equal(1000, rate.Down);
    }

    [Fact]
    public void No_elapsed_time_gives_no_rate()
    {
        var meter = new NetworkMeter();
        meter.Sample(Nic("eth", 1000, 0), T0);
        Assert.Equal(0, meter.Sample(Nic("eth", 5000, 0), T0).Down);
    }

    [Fact]
    public void Smoother_ignores_small_changes()
    {
        var smoother = new RateSmoother();
        smoother.Next(100_000);
        double shown = smoother.Next(100_000);
        Assert.Equal(shown, smoother.Next(104_000));
    }

    [Fact]
    public void Smoother_follows_large_changes()
    {
        var smoother = new RateSmoother();
        smoother.Next(100_000);
        smoother.Next(100_000);
        Assert.True(smoother.Next(400_000) > 200_000);
    }

    [Fact]
    public void Smoother_settles_to_zero_when_traffic_stops()
    {
        var smoother = new RateSmoother();
        smoother.Next(2000);
        for (int i = 0; i < 6; i++)
            smoother.Next(0);
        Assert.Equal(0, smoother.Shown);
    }

    [Fact]
    public void Smoother_treats_invalid_rates_as_zero() =>
        Assert.Equal(0, new RateSmoother().Next(double.NaN));

    [Fact]
    public void Graph_right_aligns_a_short_history()
    {
        var graph = new NetworkGraph(capacity: 5);
        graph.Add(10);
        graph.Add(20);
        var points = graph.Points(40, 10);
        Assert.Equal([30d, 40d], points.Select(p => p.X));
    }

    [Fact]
    public void Graph_keeps_a_fixed_number_of_samples()
    {
        var graph = new NetworkGraph(capacity: 3);
        for (int i = 1; i <= 5; i++)
            graph.Add(i);
        Assert.Equal(3, graph.Points(20, 10).Count);
    }

    [Fact]
    public void Graph_orders_points_from_oldest_to_newest()
    {
        var graph = new NetworkGraph(capacity: 3);
        foreach (var value in new[] { 1d, 2, 3, 4 })
            graph.Add(value);
        Assert.Equal(4, graph.Latest);
        Assert.Equal(0, graph.Points(20, 10)[^1].Y);
    }

    [Fact]
    public void Graph_peak_rises_at_once()
    {
        var graph = new NetworkGraph(capacity: 3);
        graph.Add(100);
        graph.Add(1000);
        Assert.Equal(1000, graph.Peak);
    }

    [Fact]
    public void Graph_peak_decays_slowly_after_the_peak_leaves()
    {
        var graph = new NetworkGraph(capacity: 2);
        graph.Add(1000);
        graph.Add(10);
        graph.Add(10);
        Assert.Equal(900, graph.Peak);
    }

    [Fact]
    public void Graph_values_stay_inside_the_height()
    {
        var graph = new NetworkGraph(capacity: 3);
        graph.Add(0);
        Assert.Equal(10, graph.Points(20, 10)[0].Y);
    }

    [Theory]
    [InlineData(1_048_000d, "1023 KB/s")]
    [InlineData(1_048_300d, "1,0 MB/s")]
    public void Rates_near_a_unit_boundary_move_up(double rate, string expected) =>
        Assert.Equal(expected, ByteFormat.Rate(rate, CultureInfo.GetCultureInfo("es-ES")));

    [Fact]
    public void Average_is_empty_before_the_first_sample() =>
        Assert.Null(new MovingAverage().Value);

    [Fact]
    public void Average_uses_the_last_three_samples()
    {
        var average = new MovingAverage(3);
        foreach (var sample in new[] { 90d, 10, 20, 30 })
            average.Add(sample);
        Assert.Equal(20, average.Value);
    }

    [Fact]
    public void Average_ignores_invalid_samples()
    {
        var average = new MovingAverage();
        average.Add(double.NaN);
        Assert.Null(average.Value);
    }

    [Theory]
    [InlineData(89.9, false)]
    [InlineData(90d, true)]
    [InlineData(null, false)]
    public void High_use_starts_at_ninety_percent(double? percent, bool expected) =>
        Assert.Equal(expected, MetricLevels.IsHighUse(percent));

    [Theory]
    [InlineData((byte)19, true)]
    [InlineData((byte)20, false)]
    [InlineData(null, false)]
    public void Battery_is_low_under_twenty_percent(byte? percent, bool expected) =>
        Assert.Equal(expected, MetricLevels.IsBatteryLow(percent));

    [Theory]
    [InlineData(false, null, BatteryState.Unreadable)]
    [InlineData(false, (byte)50, BatteryState.Unreadable)]
    [InlineData(true, null, BatteryState.NoBattery)]
    [InlineData(true, (byte)50, BatteryState.Level)]
    public void Battery_state_separates_unreadable_from_no_battery(
        bool read,
        byte? percent,
        BatteryState expected
    ) => Assert.Equal(expected, MetricLevels.Battery(read, percent));

    [Theory]
    [InlineData(1000L, 250L, 75d)]
    [InlineData(1000L, 0L, 100d)]
    [InlineData(1000L, 2000L, 0d)]
    [InlineData(0L, 0L, 0d)]
    public void Used_percent_is_clamped(long total, long free, double expected) =>
        Assert.Equal(expected, MetricLevels.UsedPercent(total, free));

    [Theory]
    [InlineData(1000L, 99L, true)]
    [InlineData(1000L, 100L, false)]
    [InlineData(0L, 0L, false)]
    public void Low_space_is_under_ten_percent_free(long total, long free, bool expected) =>
        Assert.Equal(expected, MetricLevels.IsLowOnSpace(total, free));
}
