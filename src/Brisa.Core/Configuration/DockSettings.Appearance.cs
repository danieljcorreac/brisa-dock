namespace Brisa.Core;

public partial class DockSettings
{
    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<Theme>))]
    public Theme Theme { get; set; } = Theme.Glass;

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<Material>))]
    public Material Material { get; set; } = Material.Auto;
    public double TintStrength { get; set; } = .3;

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<Edge>))]
    public Edge Edge { get; set; } = Edge.Bottom;
    public string? MonitorId { get; set; }
    public double Scale { get; set; } = 1;
    public bool AlwaysOnTop { get; set; } = true;
    public bool ReducedMotion { get; set; }
}
