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
    public static IReadOnlyList<WidgetDefinition> All { get; } = WidgetDeclarations.BuildCatalog();

    static readonly FrozenDictionary<string, WidgetDefinition> byId = All.ToFrozenDictionary(
        widget => widget.Id,
        StringComparer.Ordinal
    );

    public static WidgetDefinition? Find(string? id) =>
        id != null && byId.TryGetValue(id, out var widget) ? widget : null;
}
