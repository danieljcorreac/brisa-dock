using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class SoundTests
{
    [Theory]
    [InlineData(50, true, VolumeStep.Muted)]
    [InlineData(0, false, VolumeStep.Silent)]
    [InlineData(1, false, VolumeStep.Low)]
    [InlineData(33, false, VolumeStep.Low)]
    [InlineData(34, false, VolumeStep.Medium)]
    [InlineData(66, false, VolumeStep.Medium)]
    [InlineData(67, false, VolumeStep.High)]
    [InlineData(100, false, VolumeStep.High)]
    public void Volume_maps_to_a_glyph_step(int volume, bool muted, VolumeStep expected) =>
        Assert.Equal(expected, SoundLevels.Step(volume, muted));

    [Theory]
    [InlineData("Google Chrome", "Chrome", "chrome", "Google Chrome")]
    [InlineData(" ", "Spotify", "Spotify", "Spotify")]
    [InlineData(null, null, "vlc", "vlc")]
    [InlineData("", "", "game.exe", "game")]
    public void App_names_prefer_the_file_description(
        string? description,
        string? product,
        string process,
        string expected
    ) => Assert.Equal(expected, SoundLevels.AppName(description, product, process));

    [Fact]
    public void Repeated_names_get_a_counter() =>
        Assert.Equal(
            ["Chrome", "Spotify", "Chrome (2)", "chrome (3)"],
            SoundLevels.Distinct(["Chrome", "Spotify", "Chrome", "chrome"])
        );

    [Fact]
    public void Unique_names_stay_unchanged() =>
        Assert.Equal(["Chrome", "Spotify"], SoundLevels.Distinct(["Chrome", "Spotify"]));
}
