using System.Collections.Frozen;

namespace Brisa.Core;

public record WidgetDefinition(
    string Id,
    string Name,
    string Category,
    string Description,
    string Glyph,
    double Width
);

public static class WidgetCatalog
{
    // Explicit domain list; each domain file declares its descriptors. No reflection discovery.
    public static IReadOnlyList<IReadOnlyList<WidgetDescriptor>> Domains { get; } =
    [
        ApplicationWidgets.All,
        UsageWidgets.All,
        SystemWidgets.All,
        MediaWidgets.All,
        ProductivityWidgets.All,
        CalendarWidgets.All,
        WeatherWidgets.All,
    ];

    public static IReadOnlyList<WidgetDescriptor> Descriptors { get; } =
        Array.AsReadOnly(
            Domains.SelectMany(domain => domain).OrderBy(widget => widget.GalleryOrder).ToArray()
        );

    public static IReadOnlyList<WidgetDefinition> All { get; } =
        Array.AsReadOnly(Descriptors.Select(widget => widget.Describe()).ToArray());

    static readonly FrozenDictionary<string, WidgetDefinition> byId = All.ToFrozenDictionary(
        widget => widget.Id,
        StringComparer.Ordinal
    );

    public static WidgetDefinition? Find(string? id) =>
        id != null && byId.TryGetValue(id, out var widget) ? widget : null;
}
