namespace Brisa.Core;

/// <summary>The web search engine used by the search widget. Bing is the default.</summary>
public enum SearchEngine
{
    Bing,
    Google,
    DuckDuckGo,
    Brave,
}

/// <summary>The search widget's options, stored under its ID in <c>WidgetOptions</c>.</summary>
public sealed record SearchOptions(string? Engine = null);

public static class SearchEngines
{
    public static IReadOnlyList<SearchEngine> All { get; } =
    [SearchEngine.Bing, SearchEngine.Google, SearchEngine.DuckDuckGo, SearchEngine.Brave];

    /// <summary>The address a query is appended to, already escaped.</summary>
    public static string QueryPrefix(SearchEngine engine) =>
        engine switch
        {
            SearchEngine.Google => "https://www.google.com/search?q=",
            SearchEngine.DuckDuckGo => "https://duckduckgo.com/?q=",
            SearchEngine.Brave => "https://search.brave.com/search?q=",
            _ => SearchTarget.WebSearch,
        };

    /// <summary>The search address for <paramref name="query"/>, encoded as one query value.</summary>
    public static string Url(SearchEngine engine, string query) =>
        QueryPrefix(engine) + Uri.EscapeDataString(query);

    /// <summary>The engine's display name, which is also its brand name in every language.</summary>
    public static string Name(SearchEngine engine) =>
        engine switch
        {
            SearchEngine.Google => "Google",
            SearchEngine.DuckDuckGo => "DuckDuckGo",
            SearchEngine.Brave => "Brave",
            _ => "Bing",
        };

    /// <summary>The persisted key of an engine ("bing", "google", "duckduckgo", "brave").</summary>
    public static string Key(SearchEngine engine) => Name(engine).ToLowerInvariant();

    /// <summary>The engine for a persisted key; Bing for a missing or unknown key.</summary>
    public static SearchEngine Parse(string? key)
    {
        foreach (var engine in All)
            if (string.Equals(Key(engine), key?.Trim(), StringComparison.OrdinalIgnoreCase))
                return engine;
        return SearchEngine.Bing;
    }

    public static SearchEngine Read(DockSettings settings) =>
        Parse(settings.GetWidgetOptions(WidgetIds.Search, new SearchOptions()).Engine);

    /// <summary>
    /// Stores <paramref name="engine"/> when it differs from the current choice (a missing entry
    /// reads as Bing, so choosing Bing then writes nothing); returns whether it wrote.
    /// </summary>
    public static bool Write(DockSettings settings, SearchEngine engine)
    {
        if (Read(settings) == engine)
            return false;
        settings.SetWidgetOptions(WidgetIds.Search, new SearchOptions(Key(engine)));
        return true;
    }
}
