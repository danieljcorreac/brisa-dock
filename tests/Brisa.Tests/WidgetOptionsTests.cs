using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class WidgetOptionsTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData("""{"WidgetOptions":123}""")]
    [InlineData("""{"WidgetOptions":{"example":"wrong type"}}""")]
    [InlineData("""{"WidgetOptions":{"example":-1}}""")]
    public void Missing_or_invalid_widget_options_use_the_default(string json)
    {
        var settings = JsonSerializer.Deserialize<DockSettings>(json)!;
        Assert.Equal(23, settings.GetWidgetOptions("example", 23, value => value > 0));
    }

    [Fact]
    public void Timer_options_round_trip_and_default_to_tap_to_select()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path);
        var settings = new DockSettings();
        Assert.False(settings.GetWidgetOptions(WidgetIds.Timer, new TimerOptions()).PresetStarts);

        settings.SetWidgetOptions(WidgetIds.Timer, new TimerOptions(PresetStarts: true));
        store.Save(settings);

        Assert.True(
            store.Load().GetWidgetOptions(WidgetIds.Timer, new TimerOptions()).PresetStarts
        );
    }

    [Fact]
    public void Editing_a_widget_entry_preserves_other_entries()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path);
        var settings = new DockSettings();
        settings.SetWidgetOptions("first", "keep");
        settings.SetWidgetOptions("second", 42);
        store.Save(settings);
        settings = store.Load();
        settings.SetWidgetOptions("second", 56);
        store.Save(settings);

        var restored = store.Load();
        Assert.Equal("keep", restored.GetWidgetOptions("first", ""));
        Assert.Equal(56, restored.GetWidgetOptions("second", 0));
    }
}
