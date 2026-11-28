using System.Globalization;

namespace Brisa.Core;

/// <summary>
/// Font size rule for the value text of compact tiles: text up to five characters keeps the
/// requested size; longer text shrinks in steps so values such as "12:45:30" or "100,0%" fit.
/// </summary>
public static class TileTextFit
{
    public const int ComfortableLength = 5;

    public static double FontSize(string text, double size = 18)
    {
        int length = string.IsNullOrEmpty(text) ? 0 : new StringInfo(text).LengthInTextElements;
        return length <= ComfortableLength ? size
            : length <= 8 ? Math.Min(size, 16)
            : length <= 11 ? Math.Min(size, 13)
            : Math.Min(size, 11);
    }
}
