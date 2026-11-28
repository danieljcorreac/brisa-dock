namespace Brisa.Core;

/// <summary>
/// Stable identity, gallery position and tile geometry of a dock widget. Names, descriptions
/// and category labels come from <c>Strings/es/WidgetCatalog.resw</c>, keyed by ID.
/// </summary>
public sealed record WidgetDescriptor(
    string Id,
    int GalleryOrder,
    string CategoryKey,
    string Glyph,
    double Width
)
{
    internal WidgetDefinition Describe() =>
        WidgetCatalogResources.Describe(Id, CategoryKey, Glyph, Width);
}
