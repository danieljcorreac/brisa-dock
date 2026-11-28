namespace Brisa.WinUI;

/// <summary>
/// Review-only high-contrast fixtures: representative Windows high-contrast colors that replace
/// the system ones, so the contrast path can be checked without changing a global Windows
/// setting. Only active with <c>--check-visual --review-fixtures</c>.
/// </summary>
internal static class ContrastReview
{
    /// <summary>The colors of the classic Windows "High Contrast Black" theme.</summary>
    public static readonly ContrastPalette Dark = new(
        Background: "#000000",
        Foreground: "#FFFFFF",
        Highlight: "#1AEBFF",
        HighlightText: "#000000",
        GrayText: "#3FF23F"
    );

    /// <summary>The colors of the classic Windows "High Contrast White" theme.</summary>
    public static readonly ContrastPalette Light = new(
        Background: "#FFFFFF",
        Foreground: "#000000",
        Highlight: "#37006E",
        HighlightText: "#FFFFFF",
        GrayText: "#600000"
    );

    public static ContrastPalette? Requested(LaunchOptions options) =>
        !options.ReviewFixtures ? null
        : options.Has("--review-high-contrast-light") ? Light
        : options.Has("--review-high-contrast") ? Dark
        : null;
}
