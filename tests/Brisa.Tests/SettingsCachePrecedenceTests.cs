using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

// A rollback to v0.17.7 writes quota history and the weather reading into dock.json again,
// while the newer sidecar stays behind. Upgrading again must merge both copies.
public sealed class SettingsCachePrecedenceTests
{
    static readonly DateTimeOffset start = new(2026, 1, 25, 12, 0, 0, TimeSpan.Zero);
    static readonly WeatherLocation place = new("Fixture", "Fixture region", 12, 34);

    static QuotaSample Sample(int minute, double used = 10) =>
        new("claude", "session", used, start.AddMinutes(minute), null, "code");

    static QuotaSample[] Samples(params int[] minutes) => [.. minutes.Select(m => Sample(m))];

    static WeatherCache Weather(int minute, double temperature) =>
        new(place, new(temperature, null, null, 0, true, start.AddMinutes(minute)));

    static string DockPath(TemporaryDirectory temp) => Path.Combine(temp.Path, "dock.json");

    static string CachePath(TemporaryDirectory temp) =>
        Path.Combine(temp.Path, SettingsStore.CacheFileName);

    // Saves with the current store, then lets the v0.17.7 model edit dock.json.
    static void SaveThenRollBack(
        TemporaryDirectory temp,
        DockSettings current,
        Action<DockSettings0177> useOldVersion
    )
    {
        new SettingsStore(temp.Path).Save(current);
        var old = JsonSerializer.Deserialize<DockSettings0177>(File.ReadAllText(DockPath(temp)))!;
        useOldVersion(old);
        File.WriteAllText(DockPath(temp), JsonSerializer.Serialize(old));
    }

    [Fact]
    public void Samples_from_both_versions_survive_ordered_and_deduplicated()
    {
        using var temp = new TemporaryDirectory();
        SaveThenRollBack(temp, new DockSettings { QuotaHistory = [Sample(1), Sample(3)] }, old =>
            old.QuotaHistory.AddRange([Sample(4), Sample(1), Sample(2)])
        );
        var loaded = new SettingsStore(temp.Path).Load();
        Assert.Equal(Samples(1, 2, 3, 4), loaded.QuotaHistory);
    }

    [Fact]
    public void Merged_history_keeps_the_newest_five_hundred_samples()
    {
        using var temp = new TemporaryDirectory();
        var newer = Enumerable.Range(0, 400).Select(i => Sample(i * 2)).ToList();
        var older = Enumerable.Range(0, 200).Select(i => Sample(i * 2 + 1)).ToList();
        SaveThenRollBack(temp, new DockSettings { QuotaHistory = newer }, old =>
            old.QuotaHistory.AddRange(older)
        );
        var loaded = new SettingsStore(temp.Path).Load();
        var expected = newer.Concat(older).OrderBy(s => s.At).Skip(100).ToList();
        Assert.Equal(expected, loaded.QuotaHistory);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_newer_weather_reading_wins(bool rolledBackIsNewer)
    {
        using var temp = new TemporaryDirectory();
        var sidecar = Weather(rolledBackIsNewer ? 10 : 20, 15);
        var legacy = Weather(rolledBackIsNewer ? 20 : 10, 25);
        SaveThenRollBack(
            temp,
            new DockSettings { WeatherLocation = place, WeatherCache = sidecar },
            old => old.WeatherCache = legacy
        );
        var loaded = new SettingsStore(temp.Path).Load();
        Assert.Equal(rolledBackIsNewer ? legacy : sidecar, loaded.WeatherCache);
    }

    [Fact]
    public void A_damaged_sidecar_uses_the_rolled_back_values_without_touching_dock_json()
    {
        using var temp = new TemporaryDirectory();
        SaveThenRollBack(temp, new DockSettings { WeatherLocation = place }, old =>
        {
            old.QuotaHistory.Add(Sample(5));
            old.WeatherCache = Weather(5, 20);
        });
        File.WriteAllText(CachePath(temp), "{\"QuotaHistory\":");
        string legacy = File.ReadAllText(DockPath(temp));
        var loaded = new SettingsStore(temp.Path).Load();
        Assert.Equal(Samples(5), loaded.QuotaHistory);
        Assert.Equal(Weather(5, 20), loaded.WeatherCache);
        Assert.Equal(legacy, File.ReadAllText(DockPath(temp)));
    }

    [Fact]
    public void Saving_the_merge_moves_it_out_of_dock_json()
    {
        using var temp = new TemporaryDirectory();
        SaveThenRollBack(
            temp,
            new DockSettings
            {
                WeatherLocation = place,
                WeatherCache = Weather(1, 15),
                QuotaHistory = [Sample(1)],
            },
            old =>
            {
                old.QuotaHistory.Add(Sample(2));
                old.WeatherCache = Weather(2, 25);
            }
        );
        var store = new SettingsStore(temp.Path);
        store.Save(store.Load());
        string dock = File.ReadAllText(DockPath(temp));
        Assert.DoesNotContain("\"QuotaHistory\"", dock);
        Assert.DoesNotContain("\"WeatherCache\"", dock);
        // The sidecar uses the same property names as the legacy shape.
        var cached = JsonSerializer.Deserialize<DockSettings0177>(
            File.ReadAllText(CachePath(temp))
        )!;
        Assert.Equal(Samples(1, 2), cached.QuotaHistory);
        Assert.Equal(Weather(2, 25), cached.WeatherCache);
    }

    [Fact]
    public void Upgrading_without_a_sidecar_still_migrates_the_legacy_values()
    {
        using var temp = new TemporaryDirectory();
        var old = new DockSettings0177
        {
            WeatherLocation = place,
            WeatherCache = Weather(3, 18),
            QuotaHistory = [Sample(2), Sample(1)],
        };
        string legacy = JsonSerializer.Serialize(old);
        File.WriteAllText(DockPath(temp), legacy);
        var loaded = new SettingsStore(temp.Path).Load();
        Assert.Equal(Samples(2, 1), loaded.QuotaHistory);
        Assert.Equal(Weather(3, 18), loaded.WeatherCache);
        Assert.Equal(legacy, File.ReadAllText(DockPath(temp)));
        Assert.Contains("\"QuotaHistory\"", File.ReadAllText(CachePath(temp)));
    }

    [Fact]
    public void A_fresh_installation_starts_empty_and_writes_nothing()
    {
        using var temp = new TemporaryDirectory();
        var loaded = new SettingsStore(temp.Path).Load();
        Assert.Empty(loaded.QuotaHistory);
        Assert.Null(loaded.WeatherCache);
        Assert.Empty(Directory.EnumerateFileSystemEntries(temp.Path));
    }
}
