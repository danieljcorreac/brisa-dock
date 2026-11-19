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
