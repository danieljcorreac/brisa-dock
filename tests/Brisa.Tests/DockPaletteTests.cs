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
    [InlineData(true, "#966019")]
    [InlineData(false, "#E9B16C")]
    public void Quota_warning_preserves_the_existing_palette(bool light, string warning) =>
        Assert.Equal(
            warning,
            new DockPalette(light, Midnight: false, Translucent: !light).QuotaWarning
        );

    [Theory]
    [InlineData(true, "#276B43", "#8A5A00", "#B3261E")]
    [InlineData(false, "#8FD9A0", "#F2C46D", "#FF9A8F")]
    public void Quota_level_inks_are_green_amber_and_red(
        bool light,
        string low,
        string medium,
        string high
    )
    {
        var palette = new DockPalette(light, Midnight: false, Translucent: !light);
        Assert.Equal(
            (low, medium, high),
            (
                palette.QuotaInk(QuotaLevel.Low),
                palette.QuotaInk(QuotaLevel.Medium),
                palette.QuotaInk(QuotaLevel.High)
            )
        );
    }

    public static TheoryData<bool, bool, bool, QuotaLevel> QuotaInkThemes()
    {
        var data = new TheoryData<bool, bool, bool, QuotaLevel>();
        foreach (
            var (light, midnight, translucent) in new[]
            {
                (true, false, false),
                (true, false, true),
                (false, false, true),
                (false, false, false),
                (false, true, false),
                (false, true, true),
            }
        )
        foreach (var level in Enum.GetValues<QuotaLevel>())
            data.Add(light, midnight, translucent, level);
        return data;
    }

    // Tiles and panel cards are translucent layers over the dock or panel background; the meter
    // track is drawn over them. Each level ink needs 3:1 against all of these.
    [Theory]
    [MemberData(nameof(QuotaInkThemes))]
    public void Quota_level_inks_keep_3_to_1_against_track_and_surfaces(
        bool light,
        bool midnight,
        bool translucent,
        QuotaLevel level
    )
    {
        var palette = new DockPalette(light, midnight, translucent);
        string ink = palette.QuotaInk(level);
        string tile = Over(palette.Tile, palette.Background);
        string panel = Over(palette.Surface, palette.Background);
        Assert.All(
            new[] { tile, panel, Over(palette.MeterTrack, tile), Over(palette.MeterTrack, panel) },
            surface => Assert.True(Contrast(ink, surface) >= 3, $"{ink} on {surface}")
        );
    }

    /// <summary>A #AARRGGBB or #RRGGBB color composited over an opaque #RRGGBB base.</summary>
    static string Over(string color, string background)
    {
        string top = color.TrimStart('#');
        double alpha = top.Length == 8 ? Convert.ToInt32(top[..2], 16) / 255d : 1;
        top = top.Length == 8 ? top[2..] : top;
        string bottom = background.TrimStart('#');
        bottom = bottom.Length == 8 ? bottom[2..] : bottom;
        string channel(int offset) =>
            (
                (int)
                    Math.Round(
                        Convert.ToInt32(top.Substring(offset, 2), 16) * alpha
                            + Convert.ToInt32(bottom.Substring(offset, 2), 16) * (1 - alpha)
                    )
            ).ToString("X2");
        return "#" + channel(0) + channel(2) + channel(4);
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

    public static TheoryData<bool, bool, string, string> ThemedTokens =>
        new()
        {
            { true, false, nameof(DockPalette.HighlightFill), "#326E62" },
            { false, false, nameof(DockPalette.HighlightFill), "#C1DACF" },
            { true, false, nameof(DockPalette.HighlightText), "#FFFFFF" },
            { false, false, nameof(DockPalette.HighlightText), "#162D29" },
            { true, false, nameof(DockPalette.Hairline), "#10000000" },
            { false, false, nameof(DockPalette.Hairline), "#10FFFFFF" },
            { true, false, nameof(DockPalette.AccentWash), "#E6F1EC" },
            { false, false, nameof(DockPalette.AccentWash), "#203F766A" },
            { true, false, nameof(DockPalette.ChoiceOutline), "#16000000" },
            { false, false, nameof(DockPalette.ChoiceOutline), "#16FFFFFF" },
            { true, false, nameof(DockPalette.IconChip), "#D5E9E1" },
            { false, false, nameof(DockPalette.IconChip), "#314E48" },
            { true, false, nameof(DockPalette.SampleCard), "#E0EAE7" },
            { false, true, nameof(DockPalette.SampleCard), "#202A39" },
            { false, false, nameof(DockPalette.SampleCard), "#354A5C" },
            { true, false, nameof(DockPalette.FolderGlyph), "#9A6835" },
            { false, false, nameof(DockPalette.FolderGlyph), "#E5BE85" },
            { true, false, nameof(DockPalette.ShortcutGlyph), "#3C6A9E" },
            { false, false, nameof(DockPalette.ShortcutGlyph), "#9DC6FF" },
            { true, false, nameof(DockPalette.FilesShortcutGlyph), "#9A6835" },
            { false, false, nameof(DockPalette.FilesShortcutGlyph), "#F5C565" },
            { true, false, nameof(DockPalette.SelectedDayText), "#FFFFFF" },
            { false, false, nameof(DockPalette.SelectedDayText), "#142B24" },
            { true, false, nameof(DockPalette.BatteryLow), "#A53E32" },
            { false, false, nameof(DockPalette.BatteryLow), "#F2A995" },
            { true, false, nameof(DockPalette.SwatchInk), "#486D63" },
            { false, false, nameof(DockPalette.SwatchInk), "#B9E9D6" },
            { true, false, nameof(DockPalette.EditingAccent), "#376F66" },
            { false, false, nameof(DockPalette.EditingAccent), "#B9E9D6" },
            { true, false, nameof(DockPalette.MetricWarning), "#9A5A14" },
            { false, false, nameof(DockPalette.MetricWarning), "#F0B46E" },
            { true, false, nameof(DockPalette.WeatherNight), "#4F5E8A" },
            { false, false, nameof(DockPalette.WeatherNight), "#C7CFF2" },
            { true, false, nameof(DockPalette.WeatherCloud), "#5B6A80" },
            { false, false, nameof(DockPalette.WeatherCloud), "#D5DCE8" },
            { true, false, nameof(DockPalette.WeatherRain), "#2E6A96" },
            { false, false, nameof(DockPalette.WeatherRain), "#A3CFF0" },
            { true, false, nameof(DockPalette.FocusBreakRing), "#3F6A9A" },
            { false, false, nameof(DockPalette.FocusBreakRing), "#A9C8F0" },
            { true, false, nameof(DockPalette.MeterTrack), "#B9C2CD" },
            { false, false, nameof(DockPalette.MeterTrack), "#33A0AAB8" },
            { false, true, nameof(DockPalette.MeterTrack), "#33A0AAB8" },
        };

    [Theory]
    [MemberData(nameof(ThemedTokens))]
    public void Moved_themed_tokens_keep_their_exact_values(
        bool light,
        bool midnight,
        string token,
        string expected
    )
    {
        var palette = new DockPalette(light, midnight, Translucent: !light && !midnight);
        string actual = (string)typeof(DockPalette).GetProperty(token)!.GetValue(palette)!;
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(nameof(DockColors.Transparent), "#00FFFFFF")]
    [InlineData(nameof(DockColors.White), "#FFFFFF")]
    [InlineData(nameof(DockColors.MeterTrack), "#33A0AAB8")]
    [InlineData(nameof(DockColors.FolderGroupGlyph), "#24364A")]
    [InlineData(nameof(DockColors.FilesShortcutGlyph), "#F5C565")]
    [InlineData(nameof(DockColors.ShortcutGlyph), "#9DC6FF")]
    [InlineData(nameof(DockColors.ClaudeMark), "#A66142")]
    [InlineData(nameof(DockColors.CodexMark), "#275E53")]
    [InlineData(nameof(DockColors.ClaudeMarkBackground), "#FFE9DB")]
    [InlineData(nameof(DockColors.CodexMarkBackground), "#ECF7F3")]
    [InlineData(nameof(DockColors.ClaudeTileAccent), "#EAB494")]
    [InlineData(nameof(DockColors.CodexTileAccent), "#A8DECE")]
    [InlineData(nameof(DockColors.SwatchSkyStart), "#596B9A")]
    [InlineData(nameof(DockColors.SwatchSkyEnd), "#D9A68B")]
    [InlineData(nameof(DockColors.SwatchSun), "#6FAACCBF")]
    [InlineData(nameof(DockColors.SwatchPane), "#60FFFFFF")]
    [InlineData(nameof(DockColors.SwatchWarmChip), "#D3A283")]
    [InlineData(nameof(DockColors.SwatchWarmGlyph), "#332A27")]
    [InlineData(nameof(DockColors.SwatchCoolChip), "#A9D8C6")]
    [InlineData(nameof(DockColors.SwatchCoolGlyph), "#243B35")]
    [InlineData(nameof(DockColors.ChoiceSkyStart), "#627DA0")]
    [InlineData(nameof(DockColors.ChoiceSkyMiddle), "#B48E98")]
    [InlineData(nameof(DockColors.ChoiceSkyEnd), "#A6C0A6")]
    [InlineData(nameof(DockColors.ChoicePane), "#40FFFFFF")]
    public void Fixed_colors_keep_their_exact_values(string name, string expected) =>
        Assert.Equal(expected, (string)typeof(DockColors).GetField(name)!.GetValue(null)!);

    [Theory]
    [InlineData("blue", "#88BCFF")]
    [InlineData("peach", "#F2BE93")]
    [InlineData("violet", "#BAA6EE")]
    [InlineData("rose", "#EBA8BD")]
    [InlineData("mint", "#A7D8C5")]
    [InlineData("", "#A7D8C5")]
    public void Group_accents_keep_their_exact_values(string accent, string expected) =>
        Assert.Equal(expected, DockColors.GroupAccent(accent));

    [Fact]
    public void Choice_chips_keep_their_order() =>
        Assert.Equal(["#E2B797", "#B0D6C5", "#BAC9E8"], DockColors.ChoiceChips);

    [Theory]
    [InlineData(false, false, "#26364A")]
    [InlineData(false, true, "#111722")]
    [InlineData(true, false, "#EEF3FA")]
    public void Theme_swatches_equal_the_palette_background(
        bool light,
        bool midnight,
        string expected
    ) => Assert.Equal(expected, new DockPalette(light, midnight, false).Background);

    [Theory]
    [InlineData(MeterPart.Ink, SystemColorRole.Highlight)]
    [InlineData(MeterPart.Track, SystemColorRole.Window)]
    [InlineData(MeterPart.TrackEdge, SystemColorRole.WindowText)]
    public void High_contrast_meters_outline_a_window_colored_track(
        MeterPart part,
        SystemColorRole expected
    ) => Assert.Equal(expected, MeterContrast.For(part));

    [Fact]
    public void High_contrast_meter_track_never_shares_the_fill_color() =>
        Assert.NotEqual(MeterContrast.For(MeterPart.Ink), MeterContrast.For(MeterPart.Track));

    [Fact]
    public void Light_meter_track_stands_out_from_the_light_background()
    {
        var palette = new DockPalette(Light: true, Midnight: false, Translucent: false);
        Assert.True(Contrast(palette.MeterTrack, palette.Background) >= 1.5);
    }

    [Theory]
    [InlineData(nameof(DockPalette.FocusRing))]
    [InlineData(nameof(DockPalette.FocusBreakRing))]
    [InlineData(nameof(DockPalette.ProductivityProgress))]
    [InlineData(nameof(DockPalette.MetricAccent))]
    [InlineData(nameof(DockPalette.QuotaWarning))]
    [InlineData(nameof(DockPalette.QuotaLow))]
    [InlineData(nameof(DockPalette.QuotaMedium))]
    [InlineData(nameof(DockPalette.QuotaHigh))]
    public void Light_meter_inks_stay_distinct_from_the_track(string ink)
    {
        var palette = new DockPalette(Light: true, Midnight: false, Translucent: false);
        string color = (string)typeof(DockPalette).GetProperty(ink)!.GetValue(palette)!;
        Assert.True(Contrast(color, palette.MeterTrack) >= 2.4);
    }

    /// <summary>WCAG contrast ratio of two opaque #RRGGBB colors.</summary>
    static double Contrast(string first, string second)
    {
        static double Luminance(string hex)
        {
            double Channel(int offset)
            {
                double value = Convert.ToInt32(hex.Substring(1 + offset, 2), 16) / 255d;
                return value <= .03928 ? value / 12.92 : Math.Pow((value + .055) / 1.055, 2.4);
            }
            return .2126 * Channel(0) + .7152 * Channel(2) + .0722 * Channel(4);
        }
        double a = Luminance(first),
            b = Luminance(second);
        return (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
    }
}
