using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class DockPaletteTests
{
    [Theory]
    [InlineData(
        true,
        false,
        false,
        "#EEF3FA",
        "#192234",
        "#59677D",
        "#C8FFFFFF",
        "#326E62",
        "#60FFFFFF",
        "#467C6C",
        "#AE3535"
    )]
    [InlineData(
        false,
        false,
        true,
        "#26364A",
        "#F1F3FA",
        "#D0D7E5",
        "#68202A3A",
        "#B9E9D6",
        "#13FFFFFF",
        "#B8E5D4",
        "#F4ABAB"
    )]
    [InlineData(
        false,
        true,
        false,
        "#111722",
        "#F1F3FA",
        "#A8B2C5",
        "#FF1B2331",
        "#B9E9D6",
        "#13FFFFFF",
        "#B8E5D4",
        "#F4ABAB"
    )]
    [InlineData(
        false,
        false,
        false,
        "#26364A",
        "#F1F3FA",
        "#A8B2C5",
        "#FF304155",
        "#B9E9D6",
        "#13FFFFFF",
        "#B8E5D4",
        "#F4ABAB"
    )]
    public void Themed_colors_match_the_existing_visual_contract(
        bool light,
        bool midnight,
        bool translucent,
        string background,
        string text,
        string muted,
        string surface,
        string accent,
        string tile,
        string metricAccent,
        string validationInk
    )
    {
        var palette = new DockPalette(light, midnight, translucent);
        Assert.Equal(
            (background, text, muted, surface, accent, tile, metricAccent, validationInk),
            (
                palette.Background,
                palette.Text,
                palette.Muted,
                palette.Surface,
                palette.Accent,
                palette.Tile,
                palette.MetricAccent,
                palette.ValidationInk
            )
        );
    }
}
