namespace Brisa.Core;

/// <summary>Windows system color roles that high contrast themes define.</summary>
public enum SystemColorRole
{
    Window,
    WindowText,
    Highlight,
    HighlightText,
    GrayText,
}

/// <summary>The drawn parts of a meter bar or ring.</summary>
public enum MeterPart
{
    Ink,
    Track,
    TrackEdge,
}

/// <summary>
/// System colors for meters in high contrast. The fill uses the highlight color; the track takes
/// the window color with a window-text outline, so an empty or low meter never reads as full and
/// the fill always stands against the window background, whatever the theme's gray-text color.
/// </summary>
public static class MeterContrast
{
    public static SystemColorRole For(MeterPart part) =>
        part switch
        {
            MeterPart.Ink => SystemColorRole.Highlight,
            MeterPart.Track => SystemColorRole.Window,
            _ => SystemColorRole.WindowText,
        };
}
