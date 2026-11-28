using System.Xml.Linq;

namespace Brisa.Core;

public static class WidgetCatalogResources
{
    const string NeutralResource = "Brisa.WidgetCatalog.es.resw";
    static readonly Lazy<Dictionary<string, string>> text = new(LoadNeutral);

    public static WidgetDefinition Describe(
        string id,
        string categoryKey,
        string glyph,
        double width
    ) =>
        new(
            id,
            text.Value[id + ".Name"],
            text.Value["Category." + categoryKey],
            text.Value[id + ".Description"],
            glyph,
            width
        );

    static Dictionary<string, string> LoadNeutral()
    {
        using var stream = typeof(WidgetCatalogResources).Assembly.GetManifestResourceStream(
            NeutralResource
        )
            ?? throw new InvalidOperationException(
                $"Missing widget catalog resource: {NeutralResource}"
            );
        return XDocument
            .Load(stream)
            .Root!.Elements("data")
            .ToDictionary(
                item => item.Attribute("name")!.Value,
                item => item.Element("value")!.Value,
                StringComparer.Ordinal
            );
    }
}
