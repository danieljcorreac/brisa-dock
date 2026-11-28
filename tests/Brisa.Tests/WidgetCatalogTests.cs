using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class WidgetCatalogTests
{
    [Fact]
    public void A_catalog_of_200_definitions_does_not_create_inactive_widgets()
    {
        var catalog = Enumerable
            .Range(1, 200)
            .Select(i => new WidgetDefinition(
                $"fixture-{i}",
                "Fixture",
                "Fixture",
                "Fixture",
                "?",
                80
            ))
            .ToArray();
        var factories = new WidgetFactories<string>(catalog);
        var created = new List<string>();
        foreach (var definition in catalog)
            factories.Register(definition.Id, () =>
            {
                created.Add(definition.Id);
                return definition.Id;
            });

        factories.ValidateRegistration();
        Assert.Empty(created);
        Assert.Equal("fixture-200", factories.Create("fixture-200"));
        Assert.Equal("fixture-200", Assert.Single(created));
    }

    [Fact]
    public void A_factory_must_have_a_catalog_entry()
    {
        var factories = new WidgetFactories<string>(WidgetCatalog.All);
        Assert.Throws<InvalidOperationException>(() => factories.Register("fixture", () => ""));
    }

    [Fact]
    public void A_catalog_entry_must_have_a_factory()
    {
        var factories = new WidgetFactories<string>(WidgetCatalog.All);
        Assert.Throws<InvalidOperationException>(factories.ValidateRegistration);
    }

    [Fact]
    public void Descriptors_have_unique_ids_and_valid_presentation_data()
    {
        Assert.Equal(
            WidgetCatalog.All.Count,
            WidgetCatalog.All.Select(w => w.Id).Distinct().Count()
        );
        Assert.All(WidgetCatalog.All, widget =>
        {
            Assert.False(string.IsNullOrWhiteSpace(widget.Id));
            Assert.False(string.IsNullOrWhiteSpace(widget.Name));
            Assert.False(string.IsNullOrWhiteSpace(widget.Description));
            Assert.False(string.IsNullOrWhiteSpace(widget.Glyph));
            Assert.True(double.IsFinite(widget.Width) && widget.Width > 0);
            Assert.Same(widget, WidgetCatalog.Find(widget.Id));
        });
    }

    [Fact]
    public void Default_settings_reference_only_registered_descriptors()
    {
        Assert.All(new DockSettings().Widgets, id => Assert.NotNull(WidgetCatalog.Find(id)));
    }

    const string Desktop = "Escritorio";
    const string Ai = "Inteligencia artificial";
    const string YourDay = "Tu día";
    const string Time = "Tiempo y relojes";
    const string Files = "Aplicaciones y archivos";

    // Pinned gallery order and presentation of the shipped widgets. Changing any row changes
    // persisted layouts or the visible gallery and needs a product decision.
    static readonly (string Id, string Category, string Glyph, double Width)[] ShippedWidgets =
    [
        ("apps", Desktop, "", 220),
        ("claude", Ai, "", 226),
        ("chatgpt", Ai, "", 226),
        ("system", Desktop, "", 112),
        ("battery", Desktop, "", 80),
        ("sound", Desktop, "", 62),
        ("clock", YourDay, "", 114),
        ("tasks", YourDay, "", 80),
        ("notes", YourDay, "", 66),
        ("focus", YourDay, "", 84),
        ("music", YourDay, "", 164),
        ("weather", YourDay, "", 96),
        ("ai-limits", Ai, "", 276),
        ("timer", YourDay, "", 92),
        ("stopwatch", YourDay, "", 96),
        ("day-progress", Time, "", 100),
        ("month-progress", Time, "", 100),
        ("year-progress", Time, "", 100),
        ("date", Time, "", 128),
        ("day-number", Time, "", 72),
        ("world-time", Time, "", 120),
        ("storage", Desktop, "", 110),
        ("network", Desktop, "", 120),
        ("search", Files, "", 62),
        ("recycle-bin", Files, "", 72),
        ("keyboard", Desktop, "", 62),
        ("cpu", Desktop, "", 76),
        ("ram", Desktop, "", 76),
    ];

    [Fact]
    public void Shipped_widgets_keep_their_order_and_presentation()
    {
        Assert.Equal(
            ShippedWidgets,
            WidgetCatalog.All.Select(w => (w.Id, w.Category, w.Glyph, w.Width)).ToArray()
        );
    }

    [Fact]
    public void Categories_keep_their_display_order()
    {
        Assert.Equal(
            [
                "Escritorio",
                "Inteligencia artificial",
                "Tu día",
                "Tiempo y relojes",
                "Aplicaciones y archivos",
            ],
            WidgetCatalog.All.Select(w => w.Category).Distinct()
        );
    }
}
