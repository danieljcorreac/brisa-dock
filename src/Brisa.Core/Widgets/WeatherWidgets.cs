namespace Brisa.Core;

public static class WeatherWidgets
{
    public static readonly WidgetDescriptor Weather = new(
        WidgetIds.Weather,
        120,
        "YourDay",
        "\uE753",
        96
    );

    public static IReadOnlyList<WidgetDescriptor> All { get; } = [Weather];
}
