using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class WidgetCatalogTests
{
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
