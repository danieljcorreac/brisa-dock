namespace Brisa.Core;

public static class ApplicationWidgets
{
    public static readonly WidgetDescriptor Apps = new(
        WidgetIds.Apps,
        10,
        "Desktop",
        "\uE8A5",
        220
    );
    public static readonly WidgetDescriptor Search = new(
        WidgetIds.Search,
        240,
        "ApplicationsAndFiles",
        "\uE721",
        62
    );
    public static readonly WidgetDescriptor RecycleBin = new(
        WidgetIds.RecycleBin,
        250,
        "ApplicationsAndFiles",
        "\uE74D",
        72
    );
    public static readonly WidgetDescriptor Keyboard = new(
        WidgetIds.Keyboard,
        260,
        "Desktop",
        "\uE765",
        62
    );

    public static IReadOnlyList<WidgetDescriptor> All { get; } =
    [Apps, Search, RecycleBin, Keyboard];
}
