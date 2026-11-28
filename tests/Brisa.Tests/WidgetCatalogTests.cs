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
        ("apps", Desktop, "\uE8A5", 220),
        ("claude", Ai, "\uE8D4", 226),
        ("chatgpt", Ai, "\uE99A", 226),
        ("system", Desktop, "\uE9D9", 112),
        ("battery", Desktop, "\uE83F", 80),
        ("sound", Desktop, "\uE767", 62),
        ("clock", YourDay, "\uE787", 114),
        ("tasks", YourDay, "\uE73A", 80),
        ("notes", YourDay, "\uE70B", 158),
        ("focus", YourDay, "\uE916", 84),
        ("music", YourDay, "\uE8D6", 164),
        ("weather", YourDay, "\uE753", 96),
        ("ai-limits", Ai, "\uE99A", 276),
        ("timer", YourDay, "\uE916", 92),
        ("stopwatch", YourDay, "\uE768", 96),
        ("day-progress", Time, "\uE787", 100),
        ("month-progress", Time, "\uE787", 100),
        ("year-progress", Time, "\uE787", 100),
        ("date", Time, "\uE787", 128),
        ("day-number", Time, "\uE787", 72),
        ("world-time", Time, "\uE774", 120),
        ("storage", Desktop, "\uEDA2", 110),
        ("network", Desktop, "\uE839", 120),
        ("search", Files, "\uE721", 62),
        ("recycle-bin", Files, "\uE74D", 72),
        ("keyboard", Desktop, "\uE765", 62),
        ("cpu", Desktop, "\uE9D9", 76),
        ("ram", Desktop, "\uE950", 76),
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
