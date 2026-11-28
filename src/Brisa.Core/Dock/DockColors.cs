namespace Brisa.Core;

/// <summary>Theme-independent colors shared by the dock UI; themed colors live in <see cref="DockPalette"/>.</summary>
public static class DockColors
{
    public const string Transparent = "#00FFFFFF";
    public const string White = "#FFFFFF";
    public const string MeterTrack = "#33A0AAB8";

    public const string FolderGroupGlyph = "#24364A";
    public const string FilesShortcutGlyph = "#F5C565";
    public const string ShortcutGlyph = "#9DC6FF";

    public const string ClaudeMark = "#A66142";
    public const string CodexMark = "#275E53";
    public const string ClaudeMarkBackground = "#FFE9DB";
    public const string CodexMarkBackground = "#ECF7F3";
    public const string ClaudeTileAccent = "#EAB494";
    public const string CodexTileAccent = "#A8DECE";

    public static string GroupAccent(string accent) =>
        accent switch
        {
            "blue" => "#88BCFF",
            "peach" => "#F2BE93",
            "violet" => "#BAA6EE",
            "rose" => "#EBA8BD",
            _ => "#A7D8C5",
        };

    // Illustrations in the appearance and layout choosers.
    public const string SwatchSkyStart = "#596B9A";
    public const string SwatchSkyEnd = "#D9A68B";
    public const string SwatchSun = "#6FAACCBF";
    public const string SwatchPane = "#60FFFFFF";
    public const string SwatchWarmChip = "#D3A283";
    public const string SwatchWarmGlyph = "#332A27";
    public const string SwatchCoolChip = "#A9D8C6";
    public const string SwatchCoolGlyph = "#243B35";

    public const string ChoiceSkyStart = "#627DA0";
    public const string ChoiceSkyMiddle = "#B48E98";
    public const string ChoiceSkyEnd = "#A6C0A6";
    public const string ChoicePane = "#40FFFFFF";
    public static readonly string[] ChoiceChips = ["#E2B797", "#B0D6C5", "#BAC9E8"];
}
