namespace Brisa.Core;

public static class MediaWidgets
{
    public static readonly WidgetDescriptor Sound = new(
        WidgetIds.Sound,
        60,
        "Desktop",
        "\uE767",
        62
    );
    public static readonly WidgetDescriptor Music = new(
        WidgetIds.Music,
        110,
        "YourDay",
        "\uE8D6",
        164
    );

    public static IReadOnlyList<WidgetDescriptor> All { get; } = [Sound, Music];
}
