namespace Brisa.Core;

public static class ProductivityWidgets
{
    public static readonly WidgetDescriptor Tasks = new(
        WidgetIds.Tasks,
        80,
        "YourDay",
        "\uE73A",
        80
    );
    public static readonly WidgetDescriptor Notes = new(
        WidgetIds.Notes,
        90,
        "YourDay",
        "\uE70B",
        158
    );
    public static readonly WidgetDescriptor Focus = new(
        WidgetIds.Focus,
        100,
        "YourDay",
        "\uE916",
        84
    );
    public static readonly WidgetDescriptor Timer = new(
        WidgetIds.Timer,
        140,
        "YourDay",
        "\uE916",
        92
    );
    public static readonly WidgetDescriptor Stopwatch = new(
        WidgetIds.Stopwatch,
        150,
        "YourDay",
        "\uE768",
        96
    );

    public static IReadOnlyList<WidgetDescriptor> All { get; } =
    [Tasks, Notes, Focus, Timer, Stopwatch];
}
