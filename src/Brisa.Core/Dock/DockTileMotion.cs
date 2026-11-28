namespace Brisa.Core;

/// <summary>How a dock tile reacts to the pointer.</summary>
public enum DockTileKind
{
    /// <summary>Bare icon (applications, groups, dock controls): magnifies on hover.</summary>
    Icon,

    /// <summary>Widget tile with filled content: lifts slightly on hover.</summary>
    Content,
}

/// <summary>Hover and press scale for dock tiles; the press feedback composes with hover.</summary>
public static class DockTileMotion
{
    public const double ContentHoverScale = 1.025;
    public const double PressScale = .97;
    public const int HoverInMs = 130;
    public const int HoverOutMs = 160;
    public const int PressMs = 90;

    /// <param name="magnification">The user's icon magnification setting (1 = none).</param>
    public static double Scale(DockTileKind kind, double magnification, bool hovered, bool pressed)
    {
        double hover =
            !hovered ? 1
            : kind == DockTileKind.Icon ? magnification
            : ContentHoverScale;
        return pressed ? hover * PressScale : hover;
    }
}
