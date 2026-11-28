using System.Globalization;

namespace Brisa.Core;

public static class NoteText
{
    public const int TitleLength = 60;

    public static string Normalize(string text) => text.Replace("\r\n", "\n").Replace('\r', '\n');

    /// <summary>
    /// First non-empty line, trimmed. Longer lines are cut at <paramref name="maxLength"/> text
    /// elements (never inside an emoji or a combining sequence) and end with "…".
    /// </summary>
    public static string Title(string text, int maxLength = TitleLength)
    {
        string title = Normalize(text)
            .Split('\n')
            .FirstOrDefault(line => !string.IsNullOrWhiteSpace(line))
            ?.Trim()
            ?? "";
        var elements = new StringInfo(title);
        if (elements.LengthInTextElements <= maxLength)
            return title;
        return elements.SubstringByTextElements(0, Math.Max(1, maxLength - 1)).TrimEnd() + "…";
    }
}
