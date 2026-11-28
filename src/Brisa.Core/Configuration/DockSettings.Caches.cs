namespace Brisa.Core;

public partial class DockSettings
{
    public WeatherLocation? WeatherLocation { get; set; }
    public WeatherCache? WeatherCache { get; set; }
    public List<QuotaSample> QuotaHistory { get; set; } = [];
    public bool QuotaAlerts { get; set; }
    public int QuotaAlertPercent { get; set; } = 85;
    public List<string> QuotaAlerted { get; set; } = [];
}
