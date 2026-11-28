namespace Brisa.Core;

public partial class DockSettings
{
    public bool Clock12Hour { get; set; }
    public bool ClockSeconds { get; set; }
    public double WidgetSpacing { get; set; } = 4;
    public double DockPadding { get; set; } = 12;
    public double EdgeDistance { get; set; } = 12;
    public int WidthPercent { get; set; }
    public double Magnification { get; set; } = 1.18;
    public int IconSize { get; set; } = 30;
    public bool ShowRunningApps { get; set; } = true;
    public bool AppCards { get; set; }
    public bool HoverNames { get; set; } = true;
    public string WorldTimeZone { get; set; } = "UTC";
}
