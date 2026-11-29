namespace Brisa.Core;

public enum SearchTargetKind
{
    /// <summary>Nothing typed.</summary>
    Empty,

    /// <summary>Free text: searched on the web.</summary>
    Web,

    /// <summary>A web address: "https://…", "http://…" or "www.…".</summary>
    Address,

    /// <summary>A fully qualified file system path (after expanding %VARIABLES%).</summary>
    Path,

    /// <summary>A Windows location or page: "shell:…" or "ms-settings:…".</summary>
    Shell,
}

/// <summary>
/// What the search panel does with its text, decided without touching the file system: whether
/// a path exists is checked separately (off the interface thread, since network paths can block).
/// </summary>
public readonly record struct SearchTarget(SearchTargetKind Kind, string Target)
{
    public const string WebSearch = "https://www.bing.com/search?q=";

    /// <summary>Whether the target is opened rather than searched for.</summary>
    public bool Opens =>
        Kind is SearchTargetKind.Address or SearchTargetKind.Path or SearchTargetKind.Shell;

    /// <param name="input">The typed text.</param>
    /// <param name="expand">
    /// Expands environment variables ("%USERPROFILE%"); the app passes
    /// <see cref="Environment.ExpandEnvironmentVariables(string)"/>.
    /// </param>
    /// <param name="engine">The engine free text is searched with.</param>
    public static SearchTarget Classify(
        string? input,
        Func<string, string>? expand = null,
        SearchEngine engine = SearchEngine.Bing
    )
    {
        string text = (input ?? "").Trim();
        if (text.Length == 0)
            return new(SearchTargetKind.Empty, "");
        if (
            text.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase)
        )
            return text.Contains(' ') ? Search(text, engine) : new(SearchTargetKind.Shell, text);
        if (
            (
                text.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                || text.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            )
            && !text.Contains(' ')
            && Uri.TryCreate(text, UriKind.Absolute, out var web)
            && web.Host.Length > 0
        )
            return new(SearchTargetKind.Address, text);
        if (
            text.StartsWith("www.", StringComparison.OrdinalIgnoreCase)
            && text.Length > 4
            && !text.Contains(' ')
            && Uri.TryCreate("https://" + text, UriKind.Absolute, out _)
        )
            return new(SearchTargetKind.Address, "https://" + text);
        string path = text.Contains('%') && expand != null ? expand(text) : text;
        // Quotes from "Copy as path" are not part of the path.
        if (path.Length > 1 && path[0] == '"' && path[^1] == '"')
            path = path[1..^1];
        path = path.Replace('/', '\\');
        if (path.Length == 2 && char.IsAsciiLetter(path[0]) && path[1] == ':')
            path += "\\";
        if (
            path.IndexOfAny(System.IO.Path.GetInvalidPathChars()) < 0
            && System.IO.Path.IsPathFullyQualified(path)
        )
            return new(SearchTargetKind.Path, path);
        return Search(text, engine);
    }

    static SearchTarget Search(string text, SearchEngine engine) =>
        new(SearchTargetKind.Web, SearchEngines.Url(engine, text));
}
