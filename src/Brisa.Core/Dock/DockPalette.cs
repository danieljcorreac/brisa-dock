namespace Brisa.Core;

public readonly record struct DockPalette(bool Light, bool Midnight, bool Translucent)
{
    public string Background =>
        Light ? "#EEF3FA"
        : Midnight ? "#111722"
        : "#26364A";
    public string Text => Light ? "#192234" : "#F1F3FA";
    public string Muted =>
        Light ? "#59677D"
        : Translucent ? "#D0D7E5"
        : "#A8B2C5";
    public string Surface =>
        Light ? "#C8FFFFFF"
        : Translucent ? "#68202A3A"
        : Midnight ? "#FF1B2331"
        : "#FF304155";
    public string Accent => Light ? "#326E62" : "#B9E9D6";
    public string Tile => Light ? "#60FFFFFF" : "#13FFFFFF";
    public string MetricAccent => Light ? "#467C6C" : "#B8E5D4";
    public string ValidationInk => Light ? "#AE3535" : "#F4ABAB";
    public string SelectionOutline => Light ? "#60778B" : "#748194";
    public string EditingAccent => Light ? "#376F66" : "#B9E9D6";
    public string GroupOutline => Light ? "#55376F66" : "#557EBBA8";
    public string GroupSurface => Light ? "#18FFFFFF" : "#122D5148";
    public string WidgetDivider => Light ? "#22000000" : "#30FFFFFF";
    public string WeatherIcon => Light ? "#987122" : "#E8CE8A";
    public string WeatherNight => Light ? "#4F5E8A" : "#C7CFF2";
    public string WeatherCloud => Light ? "#5B6A80" : "#D5DCE8";
    public string WeatherRain => Light ? "#2E6A96" : "#A3CFF0";
    public string MediaTilePlaceholder => Light ? "#49796A" : "#B9E9D6";
    public string MediaPanelPlaceholder => Light ? "#52766E" : "#B9E9D6";
    public string ProductivityProgress => Light ? "#467C6C" : "#B9E9D6";
    public string FocusRing => Light ? "#477F6E" : "#B9E9D6";
    public string FocusBreakRing => Light ? "#3F6A9A" : "#A9C8F0";
    public string WindowPreviewBackground => Light ? "#E3E9F1" : "#111824";
    public string ProcessorReading => Light ? "#426D62" : "#B9E9D6";
    public string HistoryGrid => Light ? "#D1DDD8" : "#3B4C48";

    /// <summary>
    /// Track of meter bars and rings. The light value stands out from the light background
    /// (about 1.6:1 instead of 1.06:1) while every meter ink keeps at least 2.5:1 against it, so
    /// the fill boundary stays the clearer edge.
    /// </summary>
    public string MeterTrack => Light ? "#B9C2CD" : DockColors.MeterTrack;
    public string HistoryTrace => Light ? "#34705D" : "#B8E5D4";
    public string QuotaWarning => Light ? "#966019" : "#E9B16C";
    public string MetricWarning => Light ? "#9A5A14" : "#F0B46E";

    /// <summary>
    /// Quota meter inks by level (<see cref="QuotaDisplay.Level"/>): green, amber and red. Each
    /// keeps at least 3:1 against the meter track and the tile and panel surfaces in its theme.
    /// </summary>
    public string QuotaLow => Light ? "#276B43" : "#8FD9A0";
    public string QuotaMedium => Light ? "#8A5A00" : "#F2C46D";
    public string QuotaHigh => Light ? "#B3261E" : "#FF9A8F";

    public string QuotaInk(QuotaLevel level) =>
        level switch
        {
            QuotaLevel.High => QuotaHigh,
            QuotaLevel.Medium => QuotaMedium,
            _ => QuotaLow,
        };

    public string ApplicationBadge => Light ? "#367669" : "#B9E9D6";
    public string HighlightFill => Light ? "#326E62" : "#C1DACF";
    public string HighlightText => Light ? "#FFFFFF" : "#162D29";
    public string Hairline => Light ? "#10000000" : "#10FFFFFF";
    public string AccentWash => Light ? "#E6F1EC" : "#203F766A";
    public string ChoiceOutline => Light ? "#16000000" : "#16FFFFFF";
    public string IconChip => Light ? "#D5E9E1" : "#314E48";
    public string SampleCard =>
        Light ? "#E0EAE7"
        : Midnight ? "#202A39"
        : "#354A5C";
    public string FolderGlyph => Light ? "#9A6835" : "#E5BE85";

    /// <summary>Fallback glyph of a shortcut whose icon is not available yet.</summary>
    public string ShortcutGlyph => Light ? "#3C6A9E" : DockColors.ShortcutGlyph;

    /// <summary>Fallback glyph of the Files shortcut and of folder shortcuts.</summary>
    public string FilesShortcutGlyph => Light ? "#9A6835" : DockColors.FilesShortcutGlyph;
    public string SelectedDayText => Light ? "#FFFFFF" : "#142B24";
    public string BatteryLow => Light ? "#A53E32" : "#F2A995";
    public string SwatchInk => Light ? "#486D63" : "#B9E9D6";
}
