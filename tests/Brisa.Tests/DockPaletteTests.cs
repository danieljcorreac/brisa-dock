using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class DockPaletteTests
{
    [Theory]
    [InlineData(true, "#55376F66", "#18FFFFFF", "#22000000")]
    [InlineData(false, "#557EBBA8", "#122D5148", "#30FFFFFF")]
    public void Dock_organization_preserves_group_and_separator_colors(
        bool light,
        string outline,
        string surface,
        string divider
    )
    {
        var palette = new DockPalette(light, Midnight: false, Translucent: !light);
        Assert.Equal(
            (outline, surface, divider),
            (palette.GroupOutline, palette.GroupSurface, palette.WidgetDivider)
        );
    }

    [Theory]
    [InlineData(true, "#966019", "#A35D3E", "#326E62")]
    [InlineData(false, "#E9B16C", "#EAB494", "#A8DECE")]
    public void Quota_tokens_preserve_the_existing_palette(
        bool light,
        string warning,
        string claude,
        string codex
    )
    {
        var palette = new DockPalette(light, Midnight: false, Translucent: !light);
        Assert.Equal(
            (warning, claude, codex),
            (palette.QuotaWarning, palette.ClaudeQuota, palette.CodexQuota)
        );
    }

    [Theory]
    [InlineData(true, "#987122", "#49796A", "#52766E", "#467C6C", "#477F6E", "#34705D")]
    [InlineData(false, "#E8CE8A", "#B9E9D6", "#B9E9D6", "#B9E9D6", "#B9E9D6", "#B8E5D4")]
    public void Weather_media_productivity_and_history_keep_their_original_inks(
        bool light,
        string weather,
        string mediaTile,
        string mediaPanel,
        string productivity,
        string focus,
        string history
    )
    {
        var palette = new DockPalette(light, Midnight: false, Translucent: !light);
        Assert.Equal(
            (weather, mediaTile, mediaPanel, productivity, focus, history),
            (
                palette.WeatherIcon,
                palette.MediaTilePlaceholder,
                palette.MediaPanelPlaceholder,
                palette.ProductivityProgress,
                palette.FocusRing,
                palette.HistoryTrace
            )
        );
    }

    public static TheoryData<bool, bool, bool, string[]> ThemedColorContracts =>
        new()
        {
            {
                true,
                false,
                false,
                [
                    "#EEF3FA",
                    "#192234",
                    "#59677D",
                    "#C8FFFFFF",
                    "#326E62",
                    "#60FFFFFF",
                    "#467C6C",
                    "#AE3535",
                ]
            },
            {
                false,
                false,
                true,
                [
                    "#26364A",
                    "#F1F3FA",
                    "#D0D7E5",
                    "#68202A3A",
                    "#B9E9D6",
                    "#13FFFFFF",
                    "#B8E5D4",
                    "#F4ABAB",
                ]
            },
            {
                false,
                true,
                false,
                [
                    "#111722",
                    "#F1F3FA",
                    "#A8B2C5",
                    "#FF1B2331",
                    "#B9E9D6",
                    "#13FFFFFF",
                    "#B8E5D4",
                    "#F4ABAB",
                ]
            },
            {
                false,
                false,
                false,
                [
                    "#26364A",
                    "#F1F3FA",
                    "#A8B2C5",
                    "#FF304155",
                    "#B9E9D6",
                    "#13FFFFFF",
                    "#B8E5D4",
                    "#F4ABAB",
                ]
            },
        };

    // Expected order: background, text, muted, surface, accent, tile, metric accent, validation ink.
    [Theory]
    [MemberData(nameof(ThemedColorContracts))]
    public void Themed_colors_match_the_existing_visual_contract(
        bool light,
        bool midnight,
        bool translucent,
        string[] expected
    )
    {
        var palette = new DockPalette(light, midnight, translucent);
        Assert.Equal(
            expected,
            new[]
            {
                palette.Background,
                palette.Text,
                palette.Muted,
                palette.Surface,
                palette.Accent,
                palette.Tile,
                palette.MetricAccent,
                palette.ValidationInk,
            }
        );
    }
}
