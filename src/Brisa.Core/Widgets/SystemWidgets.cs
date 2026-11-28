namespace Brisa.Core;

public static class SystemWidgets
{
    public static readonly WidgetDescriptor System = new(
        WidgetIds.System,
        40,
        "Desktop",
        "\uE9D9",
        112
    );
    public static readonly WidgetDescriptor Battery = new(
        WidgetIds.Battery,
        50,
        "Desktop",
        "\uE83F",
        80
    );
    public static readonly WidgetDescriptor Storage = new(
        WidgetIds.Storage,
        220,
        "Desktop",
        "\uEDA2",
        110
    );
    public static readonly WidgetDescriptor Network = new(
        WidgetIds.Network,
        230,
        "Desktop",
        "\uE839",
        120
    );
    public static readonly WidgetDescriptor Cpu = new(WidgetIds.Cpu, 270, "Desktop", "\uE9D9", 76);
    public static readonly WidgetDescriptor Ram = new(WidgetIds.Ram, 280, "Desktop", "\uE950", 76);

    public static IReadOnlyList<WidgetDescriptor> All { get; } =
    [System, Battery, Storage, Network, Cpu, Ram];
}
