namespace Brisa.Core;

public static class UsageWidgets
{
    public static readonly WidgetDescriptor Claude = new(
        WidgetIds.Claude,
        20,
        "ArtificialIntelligence",
        "\uE8D4",
        226
    );
    public static readonly WidgetDescriptor Chatgpt = new(
        WidgetIds.Chatgpt,
        30,
        "ArtificialIntelligence",
        "\uE99A",
        226
    );
    public static readonly WidgetDescriptor AiLimits = new(
        WidgetIds.AiLimits,
        130,
        "ArtificialIntelligence",
        "\uE99A",
        276
    );

    public static IReadOnlyList<WidgetDescriptor> All { get; } = [Claude, Chatgpt, AiLimits];
}
