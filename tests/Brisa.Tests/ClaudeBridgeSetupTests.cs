using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClaudeBridgeSetupTests
{
    const string Bridge = @"C:\Program Files\Brisa\bridge\BrisaBridge.exe";
    const string Data = @"C:\Users\Ana Núñez\Brisa\data";

    [Fact]
    public void The_command_quotes_both_paths_with_forward_slashes() =>
        Assert.Equal(
            "\"C:/Program Files/Brisa/bridge/BrisaBridge.exe\" --data-dir \"C:/Users/Ana Núñez/Brisa/data\"",
            ClaudeBridgeSetup.Command(Bridge, Data)
        );

    [Fact]
    public void The_snippet_shows_quotes_as_backslash_quote() =>
        Assert.Contains(
            "\"command\": \"\\\"C:/Program Files/Brisa/bridge/BrisaBridge.exe\\\" --data-dir",
            ClaudeBridgeSetup.StatusLineSnippet(Bridge, Data)
        );

    [Fact]
    public void The_snippet_has_no_unicode_escapes() =>
        Assert.DoesNotContain("\\u", ClaudeBridgeSetup.StatusLineSnippet(Bridge, Data));

    [Fact]
    public void The_snippet_parses_back_to_the_command()
    {
        using var document = JsonDocument.Parse(ClaudeBridgeSetup.StatusLineSnippet(Bridge, Data));
        var statusLine = document.RootElement.GetProperty("statusLine");
        Assert.Equal("command", statusLine.GetProperty("type").GetString());
        Assert.Equal(
            ClaudeBridgeSetup.Command(Bridge, Data),
            statusLine.GetProperty("command").GetString()
        );
    }
}
