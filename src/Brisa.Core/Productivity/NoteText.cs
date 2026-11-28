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
        return Cut(title, maxLength);
    }

    public const int PreviewLength = 90;

    /// <summary>
    /// The text after the title line on one line: line breaks and runs of whitespace become
    /// single spaces, cut like <see cref="Title"/>. Empty when the note has only a title.
    /// </summary>
    public static string Preview(string text, int maxLength = PreviewLength)
    {
        var lines = Normalize(text).Split('\n');
        int title = Array.FindIndex(lines, line => !string.IsNullOrWhiteSpace(line));
        if (title < 0)
            return "";
        string rest = string.Join(
            ' ',
            lines
                .Skip(title + 1)
                .SelectMany(line =>
                    line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
                )
        );
        return Cut(rest, maxLength);
    }

    // Cuts at text elements, never inside an emoji or a combining sequence.
    static string Cut(string value, int maxLength)
    {
        var elements = new StringInfo(value);
        if (elements.LengthInTextElements <= maxLength)
            return value;
        return elements.SubstringByTextElements(0, Math.Max(1, maxLength - 1)).TrimEnd() + "…";
    }
}
