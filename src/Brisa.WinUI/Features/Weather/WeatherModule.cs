using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>Weather widget. The weather feature is created when its tile is first built.</summary>
internal sealed class WeatherModule(Func<WeatherFeature> weather) : IWidgetModule
{
    public void Register(WidgetRegistry registry) =>
        registry.Add(WeatherWidgets.Weather, _ => weather());
}
