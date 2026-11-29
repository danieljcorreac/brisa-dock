using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class SearchEngineTests
{
    [Theory]
    [InlineData(SearchEngine.Bing, "https://www.bing.com/search?q=brisa")]
    [InlineData(SearchEngine.Google, "https://www.google.com/search?q=brisa")]
    [InlineData(SearchEngine.DuckDuckGo, "https://duckduckgo.com/?q=brisa")]
    [InlineData(SearchEngine.Brave, "https://search.brave.com/search?q=brisa")]
    public void UrlUsesTheEnginesSearchAddress(SearchEngine engine, string expected) =>
        Assert.Equal(expected, SearchEngines.Url(engine, "brisa"));

    [Theory]
    [InlineData("tiempo en València", "tiempo%20en%20Val%C3%A8ncia")]
    [InlineData("c# & .net", "c%23%20%26%20.net")]
    [InlineData("a+b=c?", "a%2Bb%3Dc%3F")]
    [InlineData("100% fiable", "100%25%20fiable")]
    [InlineData("ruta/con/barras", "ruta%2Fcon%2Fbarras")]
    public void UrlEncodesTheQueryAsOneValue(string query, string encoded) =>
        Assert.Equal(
            "https://duckduckgo.com/?q=" + encoded,
            SearchEngines.Url(SearchEngine.DuckDuckGo, query)
        );

    [Theory]
    [InlineData("bing", SearchEngine.Bing)]
    [InlineData("google", SearchEngine.Google)]
    [InlineData("DuckDuckGo", SearchEngine.DuckDuckGo)]
    [InlineData(" brave ", SearchEngine.Brave)]
    [InlineData("yahoo", SearchEngine.Bing)]
    [InlineData("", SearchEngine.Bing)]
    [InlineData(null, SearchEngine.Bing)]
    public void ParseFallsBackToBing(string? key, SearchEngine expected) =>
        Assert.Equal(expected, SearchEngines.Parse(key));

    [Theory]
    [InlineData(SearchEngine.Bing, "bing")]
    [InlineData(SearchEngine.Google, "google")]
    [InlineData(SearchEngine.DuckDuckGo, "duckduckgo")]
    [InlineData(SearchEngine.Brave, "brave")]
    public void KeyRoundTrips(SearchEngine engine, string key)
    {
        Assert.Equal(key, SearchEngines.Key(engine));
        Assert.Equal(engine, SearchEngines.Parse(key));
    }

    [Fact]
    public void ReadDefaultsToBingWithoutOptions() =>
        Assert.Equal(SearchEngine.Bing, SearchEngines.Read(new DockSettings()));

    [Fact]
    public void ReadIgnoresAnInvalidEntry()
    {
        var settings = new DockSettings
        {
            WidgetOptions = JsonSerializer.SerializeToElement(
                new Dictionary<string, object> { [WidgetIds.Search] = 42 }
            ),
        };
        Assert.Equal(SearchEngine.Bing, SearchEngines.Read(settings));
    }

    [Fact]
    public void WriteStoresTheEngineUnderTheSearchWidget()
    {
        var settings = new DockSettings();
        Assert.True(SearchEngines.Write(settings, SearchEngine.Brave));
        Assert.Equal(
            "brave",
            settings
                .WidgetOptions!.Value.GetProperty(WidgetIds.Search)
                .GetProperty("Engine")
                .GetString()
        );
    }

    [Fact]
    public void WriteOfTheDefaultLeavesSettingsUntouched()
    {
        var settings = new DockSettings();
        Assert.False(SearchEngines.Write(settings, SearchEngine.Bing));
        Assert.Null(settings.WidgetOptions);
    }

    [Fact]
    public void WriteKeepsOtherWidgetOptions()
    {
        var settings = new DockSettings();
        settings.SetWidgetOptions("other", new SearchOptions("x"));
        SearchEngines.Write(settings, SearchEngine.Google);
        Assert.True(settings.WidgetOptions!.Value.TryGetProperty("other", out _));
    }

    [Fact]
    public void ChosenEngineSurvivesASettingsRoundTrip()
    {
        var settings = new DockSettings();
        SearchEngines.Write(settings, SearchEngine.DuckDuckGo);
        var copy = JsonSerializer.Deserialize<DockSettings>(JsonSerializer.Serialize(settings))!;
        Assert.Equal(SearchEngine.DuckDuckGo, SearchEngines.Read(copy));
    }

    [Theory]
    [InlineData(SearchEngine.Google, "https://www.google.com/search?q=hola%20mundo")]
    [InlineData(SearchEngine.Brave, "https://search.brave.com/search?q=hola%20mundo")]
    public void ClassifySearchesFreeTextWithTheChosenEngine(SearchEngine engine, string expected) =>
        Assert.Equal(
            new SearchTarget(SearchTargetKind.Web, expected),
            SearchTarget.Classify("hola mundo", engine: engine)
        );

    [Fact]
    public void ClassifyStillOpensAddressesWhateverTheEngine() =>
        Assert.Equal(
            SearchTargetKind.Address,
            SearchTarget.Classify("https://example.com", engine: SearchEngine.Google).Kind
        );
}
