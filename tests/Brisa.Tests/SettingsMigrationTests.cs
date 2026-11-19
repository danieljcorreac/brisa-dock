using System.Text.Json;
using System.Text.Json.Nodes;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class SettingsMigrationTests
{
    static readonly DateTimeOffset now = new(2026, 1, 25, 12, 0, 0, TimeSpan.Zero);
    static readonly WeatherLocation place = new("Fixture", "Fixture region", 12, 34);

    static DockSettings0177 Legacy() =>
        new()
        {
            Theme = "midnight",
            Material = "solid",
            Edge = "top",
            MonitorId = "fixture-display",
            CodexEnabled = true,
            CodexExecutable = @"C:\Fixture\codex.exe",
            ClaudeSource = "desktop",
            ClaudeDesktopDirect = true,
            Widgets = ["clock", "tasks", "apps", "claude"],
            Apps = [new("fixture", "Fixture", "notepad.exe")],
            AppGroups = [new("work", "Work", ["fixture"])],
            PinnedOrder = ["group:work"],
            Tasks = [new("task", "Fixture task", RemindAt: now)],
            Notes = [new("note", "Fixture note", now)],
            Events = [new("event", "Fixture event", now, now.AddHours(1))],
            WeatherLocation = place,
            WeatherCache = new(place, new(12, 8, 15, 0, true, now)),
            QuotaHistory = [new("claude", "session", 18, now, null)],
        };

    [Fact]
    public void Rollback_preserves_the_legacy_shape_and_user_data()
    {
        using var temp = new TemporaryDirectory();
        string path = Path.Combine(temp.Path, "dock.json");
        var old = Legacy();
        File.WriteAllText(path, JsonSerializer.Serialize(old));
        var store = new SettingsStore(temp.Path);
        var loaded = store.Load();
        // Use the canonical pinned token from the store for both sides of the comparison.
        old.PinnedOrder = loaded.PinnedOrder.ToList();
        loaded.SetWidgetOptions("example", 42);
        store.Save(loaded);
        string upgraded = File.ReadAllText(path);
        var oldAgain = JsonSerializer.Deserialize<DockSettings0177>(upgraded)!;
        var oldJson = JsonSerializer.SerializeToNode(old)!.AsObject();
        var oldAgainJson = JsonSerializer.SerializeToNode(oldAgain)!.AsObject();
        foreach (var name in new[] { "QuotaHistory", "WeatherCache" })
        {
            oldJson.Remove(name);
            oldAgainJson.Remove(name);
        }
        Assert.True(JsonNode.DeepEquals(oldJson, oldAgainJson));
        File.WriteAllText(path, JsonSerializer.Serialize(oldAgain));
        var rolledBack = store.Load();
        Assert.Equal(old.Tasks, rolledBack.Tasks);
        Assert.Equal(old.QuotaHistory, rolledBack.QuotaHistory);
    }

    [Fact]
    public void Interrupted_sidecar_migration_preserves_legacy_data()
    {
        using var temp = new TemporaryDirectory();
        string path = Path.Combine(temp.Path, "dock.json");
        string legacy = JsonSerializer.Serialize(Legacy());
        File.WriteAllText(path, legacy);
        string cachePath = Path.Combine(temp.Path, SettingsStore.CacheFileName);
        File.WriteAllText(cachePath + ".tmp", "{\"QuotaHistory\":");
        var store = new SettingsStore(temp.Path);
        var loaded = store.Load();
        Assert.Equal(legacy, File.ReadAllText(path));
        Assert.Equal(18, Assert.Single(loaded.QuotaHistory).UsedPercent);
        Assert.Equal(12, loaded.WeatherCache!.Reading.Temperature);
        Assert.True(File.Exists(cachePath));
        store.Save(loaded);
        Assert.DoesNotContain("\"WeatherCache\"", File.ReadAllText(path));
    }

    [Fact]
    public void Damaged_sidecar_does_not_invalidate_preferences()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path);
        store.Save(new DockSettings { Tasks = [new("fixture", "Keep")] });
        File.WriteAllText(Path.Combine(temp.Path, SettingsStore.CacheFileName), "{");
        var loaded = store.Load();
        Assert.Null(store.Warning);
        Assert.Single(loaded.Tasks);
        Assert.Empty(loaded.QuotaHistory);
        Assert.Null(loaded.WeatherCache);
    }

    [Fact]
    public void The_cache_survives_an_interrupted_first_settings_write()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path);
        var sample = Assert.Single(Legacy().QuotaHistory);
        string blockedWrite = Path.Combine(temp.Path, "dock.json.tmp");
        Directory.CreateDirectory(blockedWrite);
        Assert.ThrowsAny<IOException>(() =>
        {
            try
            {
                store.Save(new DockSettings { QuotaHistory = [sample] });
            }
            catch (UnauthorizedAccessException error)
            {
                throw new IOException("The temporary settings path is a directory.", error);
            }
        });
        Assert.Equal(sample, Assert.Single(store.Load().QuotaHistory));
    }

    [Fact]
    public void Portable_backup_retains_the_cache_without_importing_connections()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path);
        var previous = Legacy();
        var oldBackup = JsonSerializer.Serialize(
            new
            {
                Format = "BrisaDock.Backup",
                Version = 1,
                CreatedAt = now,
                Settings = previous,
            }
        );
        var current = new DockSettings { CodexEnabled = false };
        SettingsBackup.RestoreToStore(store, current, SettingsBackup.Read(oldBackup).Settings);
        var loaded = store.Load();
        Assert.False(loaded.CodexEnabled);
        var backup = SettingsBackup.Read(SettingsBackup.Export(loaded));
        Assert.Equal(previous.QuotaHistory, backup.Settings.QuotaHistory);
        Assert.Equal(previous.WeatherCache, backup.Settings.WeatherCache);
    }
}
