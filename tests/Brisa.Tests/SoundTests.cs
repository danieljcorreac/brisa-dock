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

    [Fact]
    public void Reading_step_follows_the_level() =>
        Assert.Equal(VolumeStep.Medium, new SoundReading(50, false).Step);

    [Fact]
    public void Tile_starts_unknown() => Assert.False(new SoundTileReadings().Known);

    [Fact]
    public void First_tick_starts_a_delayed_read() =>
        Assert.Equal(SoundTileReadings.FirstReadDelay, new SoundTileReadings().Tick()?.Delay);

    [Fact]
    public void Later_ticks_read_at_once()
    {
        var readings = new SoundTileReadings();
        readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, false));
        Assert.Equal(TimeSpan.Zero, readings.Tick()?.Delay);
    }

    [Fact]
    public void Reads_never_overlap()
    {
        var readings = new SoundTileReadings();
        readings.Tick();
        Assert.Null(readings.Tick());
    }

    [Fact]
    public void A_cancelled_read_releases_the_schedule()
    {
        var readings = new SoundTileReadings();
        readings.Complete(readings.Tick()!.Value.Ticket, null, completed: false);
        Assert.NotNull(readings.Tick());
    }

    [Fact]
    public void A_cancelled_read_changes_nothing()
    {
        var readings = new SoundTileReadings();
        Assert.False(readings.Complete(readings.Tick()!.Value.Ticket, null, completed: false));
    }

    [Fact]
    public void First_reading_is_a_change()
    {
        var readings = new SoundTileReadings();
        Assert.True(readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, false)));
    }

    [Fact]
    public void Missing_output_is_a_known_change()
    {
        var readings = new SoundTileReadings();
        Assert.True(readings.Complete(readings.Tick()!.Value.Ticket, null));
    }

    [Fact]
    public void Identical_reading_is_not_a_change()
    {
        var readings = new SoundTileReadings();
        readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, false));
        Assert.False(readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, false)));
    }

    [Fact]
    public void Mute_change_is_a_change()
    {
        var readings = new SoundTileReadings();
        readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, false));
        Assert.True(readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, true)));
    }

    [Fact]
    public void Panel_report_supersedes_a_read_in_flight()
    {
        var readings = new SoundTileReadings();
        var request = readings.Tick()!.Value;
        readings.Report(new SoundReading(80, false));
        readings.Complete(request.Ticket, new SoundReading(20, false));
        Assert.Equal(new SoundReading(80, false), readings.Current);
    }

    [Fact]
    public void Identical_panel_report_is_not_a_change()
    {
        var readings = new SoundTileReadings();
        readings.Report(new SoundReading(80, false));
        Assert.False(readings.Report(new SoundReading(80, false)));
    }

    [Fact]
    public void Restart_delays_the_next_first_read()
    {
        var readings = new SoundTileReadings();
        readings.Complete(readings.Tick()!.Value.Ticket, new SoundReading(40, false));
        readings.Restart();
        Assert.Equal(SoundTileReadings.FirstReadDelay, readings.Tick()?.Delay);
    }
}
