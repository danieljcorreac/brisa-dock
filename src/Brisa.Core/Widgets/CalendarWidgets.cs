namespace Brisa.Core;

public static class CalendarWidgets
{
    public static readonly WidgetDescriptor Clock = new(
        WidgetIds.Clock,
        70,
        "YourDay",
        "\uE787",
        114
    );
    public static readonly WidgetDescriptor DayProgress = new(
        WidgetIds.DayProgress,
        160,
        "TimeAndClocks",
        "\uE787",
        100
    );
    public static readonly WidgetDescriptor MonthProgress = new(
        WidgetIds.MonthProgress,
        170,
        "TimeAndClocks",
        "\uE787",
        100
    );
    public static readonly WidgetDescriptor YearProgress = new(
        WidgetIds.YearProgress,
        180,
        "TimeAndClocks",
        "\uE787",
        100
    );
    public static readonly WidgetDescriptor Date = new(
        WidgetIds.Date,
        190,
        "TimeAndClocks",
        "\uE787",
        128
    );
    public static readonly WidgetDescriptor DayNumber = new(
        WidgetIds.DayNumber,
        200,
        "TimeAndClocks",
        "\uE787",
        72
    );
    public static readonly WidgetDescriptor WorldTime = new(
        WidgetIds.WorldTime,
        210,
        "TimeAndClocks",
        "\uE774",
        120
    );

    public static IReadOnlyList<WidgetDescriptor> All { get; } =
    [Clock, DayProgress, MonthProgress, YearProgress, Date, DayNumber, WorldTime];
}
