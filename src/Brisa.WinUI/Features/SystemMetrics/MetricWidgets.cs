using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal sealed class CpuWidget(SystemMetricsFeature metrics) : UpdatingWidget(WidgetIds.Cpu)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        metrics.BuildCpuTile(openPanel);

    public override void OpenPanel() => metrics.ShowSystem();
}

internal sealed class RamWidget(SystemMetricsFeature metrics) : UpdatingWidget(WidgetIds.Ram)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        metrics.BuildRamTile(openPanel);

    public override void OpenPanel() => metrics.ShowSystem();
}

internal sealed class BatteryWidget(SystemMetricsFeature metrics)
    // Battery level and power source change slowly.
    : UpdatingWidget(WidgetIds.Battery, TimeSpan.FromSeconds(10))
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        metrics.BuildBatteryTile(openPanel);

    public override void OpenPanel() => metrics.ShowBattery();
}

internal sealed class StorageWidget(SystemMetricsFeature metrics)
    // The drive reading is cached for 15 seconds.
    : UpdatingWidget(WidgetIds.Storage, TimeSpan.FromSeconds(15))
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        metrics.BuildStorageTile(openPanel);

    public override void OpenPanel() => metrics.ShowStorage();
}

internal sealed class NetworkWidget(SystemMetricsFeature metrics)
    : UpdatingWidget(WidgetIds.Network)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        metrics.BuildNetworkTile(openPanel);

    public override void OpenPanel() => metrics.ShowNetwork();
}

internal sealed class RecycleBinWidget(SystemMetricsFeature metrics)
    // The bin is read off the UI thread and cached for 15 seconds; emptying refreshes at once.
    : UpdatingWidget(WidgetIds.RecycleBin, TimeSpan.FromSeconds(20))
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        metrics.BuildRecycleBinTile(openPanel);

    public override void OpenPanel() => metrics.ShowRecycleBin();
}
