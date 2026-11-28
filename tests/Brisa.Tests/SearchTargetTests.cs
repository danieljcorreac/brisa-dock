using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class SearchTargetTests
{
    static string Expand(string text) => text.Replace("%USERPROFILE%", @"C:\Profiles\Ana");

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Blank_text_is_empty(string? input) =>
        Assert.Equal(SearchTargetKind.Empty, SearchTarget.Classify(input).Kind);

    [Theory]
    [InlineData(@"C:\Users", @"C:\Users")]
    [InlineData("C:/Profiles/Ana", @"C:\Profiles\Ana")]
    [InlineData("D:", @"D:\")]
    [InlineData(@"\\server\share\docs", @"\\server\share\docs")]
    [InlineData("\"C:\\Program Files\"", @"C:\Program Files")]
    [InlineData(@"  C:\Windows  ", @"C:\Windows")]
    public void Fully_qualified_paths_are_opened(string input, string expected) =>
        Assert.Equal(
            new SearchTarget(SearchTargetKind.Path, expected),
            SearchTarget.Classify(input)
        );

    [Fact]
    public void Environment_variables_are_expanded_into_a_path() =>
        Assert.Equal(
            new SearchTarget(SearchTargetKind.Path, @"C:\Profiles\Ana\Downloads"),
            SearchTarget.Classify(@"%USERPROFILE%\Downloads", Expand)
        );

    [Theory]
    [InlineData("https://example.com/a?b=1", "https://example.com/a?b=1")]
    [InlineData("HTTP://example.com", "HTTP://example.com")]
    [InlineData("www.example.com", "https://www.example.com")]
    public void Web_addresses_are_opened(string input, string expected) =>
        Assert.Equal(
            new SearchTarget(SearchTargetKind.Address, expected),
            SearchTarget.Classify(input)
        );

    [Theory]
    [InlineData("shell:Downloads")]
    [InlineData("ms-settings:display")]
    public void Windows_locations_are_opened(string input) =>
        Assert.Equal(new SearchTarget(SearchTargetKind.Shell, input), SearchTarget.Classify(input));

    [Theory]
    [InlineData("tiempo en Madrid", "tiempo%20en%20Madrid")]
    [InlineData("Users", "Users")]
    [InlineData(@"docs\notas", "docs%5Cnotas")]
    [InlineData("https://", "https%3A%2F%2F")]
    [InlineData("www.", "www.")]
    [InlineData("shell:a b", "shell%3Aa%20b")]
    public void Other_text_is_searched_on_the_web(string input, string query) =>
        Assert.Equal(
            new SearchTarget(SearchTargetKind.Web, SearchTarget.WebSearch + query),
            SearchTarget.Classify(input)
        );

    [Theory]
    [InlineData("hola", false)]
    [InlineData(@"C:\", true)]
    [InlineData("www.example.com", true)]
    [InlineData("shell:Downloads", true)]
    public void Only_paths_addresses_and_locations_are_opened(string input, bool opens) =>
        Assert.Equal(opens, SearchTarget.Classify(input).Opens);
}
