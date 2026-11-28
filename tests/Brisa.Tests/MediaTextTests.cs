using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class MediaTextTests
{
    [Theory]
    [InlineData("Spotify.exe", "Spotify")]
    [InlineData("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", "SpotifyMusic")]
    [InlineData("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic", "ZuneMusic")]
    [InlineData("chrome.exe", "Chrome")]
    [InlineData("MSEdge", "MSEdge")]
    [InlineData(@"C:\Program Files\VideoLAN\VLC\vlc.exe", "Vlc")]
    [InlineData("308046B0AF4A39CB", "")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Source_labels_are_readable(string? id, string expected) =>
        Assert.Equal(expected, MediaText.SourceLabel(id));

    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(65, "1:05")]
    [InlineData(3599, "59:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(7384, "2:03:04")]
    [InlineData(-5, "0:00")]
    public void Durations_use_minutes_or_hours(int seconds, string expected) =>
        Assert.Equal(expected, MediaText.Duration(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Invalid_seconds_show_zero() => Assert.Equal("0:00", MediaText.Duration(double.NaN));
}
