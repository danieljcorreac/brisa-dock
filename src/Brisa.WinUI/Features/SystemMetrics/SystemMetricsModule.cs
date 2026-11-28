using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>System metric widgets. The metrics feature is created when the first tile is built.</summary>
internal sealed class SystemMetricsModule(Func<SystemMetricsFeature> metrics) : IWidgetModule
{
    public void Register(WidgetRegistry registry)
    {
        registry.Add(SystemWidgets.System, _ => metrics().CreateSystemWidget());
        registry.Add(SystemWidgets.Battery, _ => new BatteryWidget(metrics()));
        registry.Add(SystemWidgets.Storage, _ => new StorageWidget(metrics()));
        registry.Add(SystemWidgets.Network, _ => new NetworkWidget(metrics()));
        registry.Add(SystemWidgets.Cpu, _ => new CpuWidget(metrics()));
        registry.Add(SystemWidgets.Ram, _ => new RamWidget(metrics()));
    }
}
