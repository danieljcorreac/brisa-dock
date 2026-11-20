using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ConfigurationTests
{
    [Fact]
    public void Flush_coalesces_queued_writes_into_one_atomic_save()
    {
        using var temp = new TemporaryDirectory();
        var saveFixture = temp.Path;
        var queuedStore = new SettingsStore(Path.Combine(saveFixture, "queued"));
        var immediateStore = new SettingsStore(Path.Combine(saveFixture, "immediate"));
        var queuedPath = Path.Combine(queuedStore.DirectoryPath, "dock.json");
        var queuedSettings = new DockSettings { Note = "baseline" };
        queuedStore.Save(queuedSettings);
        using var saves = new SettingsSaveQueue(
            queuedStore,
            _ => Assert.Fail("Unexpected background save"),
            TimeSpan.FromMinutes(1)
        );
        for (int i = 0; i < 10; i++)
        {
            queuedSettings.Note = $"change {i}";
            saves.Queue(queuedSettings);
        }
        Assert.Contains("baseline", File.ReadAllText(queuedPath));
        saves.Flush();
        Assert.Contains("baseline", File.ReadAllText(queuedPath + ".previous"));
        Assert.Contains("change 9", File.ReadAllText(queuedPath));
        immediateStore.Save(queuedSettings);
        Assert.Equal(
            File.ReadAllBytes(Path.Combine(immediateStore.DirectoryPath, "dock.json")),
            File.ReadAllBytes(queuedPath)
        );
    }

    [Fact]
    public async Task A_failed_background_save_retains_the_snapshot_for_flush()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path);
        var path = Path.Combine(temp.Path, "dock.json");
        store.Save(new DockSettings { Note = "baseline" });
        var saveFailure = new TaskCompletionSource<Exception>(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        using var saves = new SettingsSaveQueue(store, error => saveFailure.TrySetResult(error));
        Directory.CreateDirectory(path + ".tmp");
        saves.Queue(new DockSettings { Note = "retry" });
        await saveFailure.Task.WaitAsync(
            TimeSpan.FromSeconds(10),
            TestContext.Current.CancellationToken
        );
        Assert.Contains("baseline", File.ReadAllText(path));
        Directory.Delete(path + ".tmp");
        saves.Flush();
        Assert.Contains("retry", File.ReadAllText(path));
    }

    [Fact]
    public void Preserves_legacy_setting_tokens_and_alert_keys()
    {
        foreach (
            var (property, values) in new (string, string[])[]
            {
                ("Edge", ["bottom", "top"]),
                ("Theme", ["glass", "midnight", "light"]),
                ("Material", ["auto", "solid", "translucent"]),
                ("ClaudeSource", ["code", "desktop", "off"]),
            }
        )
        {
            foreach (var literal in values)
            {
                var fixture = $"{{\"{property}\":\"{literal}\"}}";
                var roundTrip = JsonSerializer.SerializeToUtf8Bytes(
                    JsonSerializer.Deserialize<DockSettings>(fixture)
                );
                Assert.True(
                    roundTrip.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(fixture[1..^1]))
                        >= 0,
                    $"Persisted {property} token {literal} survives JSON round trip byte for byte"
                );
            }
        }
        foreach (
            var token in new[]
            {
                "\"unknown\"",
                "null",
                "\"Top\"",
                "\"MIDNIGHT\"",
                "\"SOLID\"",
                "\"Desktop\"",
            }
        )
        {
            var fixture = JsonSerializer.Deserialize<DockSettings>(
                $$"""{"Edge":{{token}},"Theme":{{token}},"Material":{{token}},"ClaudeSource":{{token}},"Note":"keep"}"""
            )!;
            fixture.Normalize();
            Assert.True(
                fixture.Edge == Edge.Bottom
                    && fixture.Theme == Theme.Glass
                    && fixture.Material == Material.Translucent
                    && fixture.ClaudeSource == ClaudeSource.Code
                    && fixture.Note == "keep",
                $"Unknown, null and noncanonical preference token {token} preserves other settings"
            );
        }
        var resetFixture = DateTimeOffset.FromUnixTimeSeconds(1800000000);
        foreach (
            var (label, kind) in new[]
            {
                ("Sesión", QuotaWindowKind.Session),
                ("Semana", QuotaWindowKind.Week),
                ("Fable", QuotaWindowKind.Fable),
            }
        )
        {
            Assert.True(
                QuotaWindows.KindOf(label) == kind
                    && UsageHistory.AlertKey("claude", new(label, 90, resetFixture))
                        == $"claude:{label}:1800000000",
                $"Typing the quota window {label} keeps its legacy alert key"
            );
        }
        var oldMidnightMaterial = JsonSerializer.Deserialize<DockSettings>(
            "{\"Theme\":\"midnight\"}"
        )!;
        oldMidnightMaterial.Normalize();
        var oldGlassMaterial = JsonSerializer.Deserialize<DockSettings>("{\"Theme\":\"glass\"}")!;
        oldGlassMaterial.Normalize();
        Assert.True(
            oldMidnightMaterial.Material == Material.Solid
                && oldGlassMaterial.Material == Material.Translucent,
            "Legacy themes preserve their material when the separate appearance preference is absent"
        );
        var independentAppearance = new DockSettings
        {
            Theme = Theme.Midnight,
            Material = Material.Translucent,
            TintStrength = .45,
        };
        independentAppearance.Normalize();
        Assert.True(
            independentAppearance.Material == Material.Translucent
                && independentAppearance.Theme == Theme.Midnight,
            "Translucency can be selected independently of the midnight color"
        );
        var materialBackup = SettingsBackup
            .Read(SettingsBackup.Export(independentAppearance))
            .Settings;
        Assert.True(
            materialBackup.Material == Material.Translucent && materialBackup.TintStrength == .45,
            "Portable copies preserve material and tint strength"
        );
        var invalidAppearance = new DockSettings
        {
            Theme = Theme.Light,
            Material = JsonSerializer
                .Deserialize<DockSettings>("{\"Material\":\"unknown\"}")!
                .Material,
            TintStrength = double.NaN,
        };
        invalidAppearance.Normalize();
        Assert.True(
            invalidAppearance.Material == Material.Translucent
                && invalidAppearance.TintStrength == .3,
            "Invalid appearance data falls back to safe values"
        );
        independentAppearance.TintStrength = 5;
        independentAppearance.Normalize();
        Assert.True(
            independentAppearance.TintStrength == .8,
            "Tint strength remains within the readable customization range"
        );
    }

    static DockSettings PortableBackupFixture() =>
        new()
        {
            Widgets = ["notes", "unknown", "notes"],
            CodexEnabled = true,
            CodexExecutable = "other.exe",
            Notes = [new("backup-note", "Preserve text", DateTimeOffset.UtcNow)],
            Events =
            [
                new(
                    "fixture-event",
                    "Reunión, equipo; \\ revisión\n" + new string('ñ', 75) + " ☀",
                    DateTimeOffset.Parse("2026-11-16T09:00:00+01:00"),
                    DateTimeOffset.Parse("2026-11-16T10:00:00+01:00")
                ),
            ],
        };

    [Fact]
    public void Portable_backup_normalizes_widgets_and_preserves_notes_and_events()
    {
        var backupParsed = SettingsBackup.Read(SettingsBackup.Export(PortableBackupFixture()));
        Assert.True(
            backupParsed.Settings.Widgets.SequenceEqual(new[] { "notes" })
                && backupParsed.Settings.Notes.Single().Text == "Preserve text"
                && backupParsed.Settings.Events.Count == 1,
            "Backup validates and normalizes widgets while preserving notes and calendar data"
        );
    }

    [Fact]
    public void Restoring_a_backup_preserves_local_connector_settings()
    {
        var current = new DockSettings { CodexEnabled = false, CodexExecutable = "trusted.exe" };
        SettingsBackup.Apply(current, PortableBackupFixture());
        Assert.False(current.CodexEnabled);
        Assert.Equal("trusted.exe", current.CodexExecutable);
    }

    [Fact]
    public void Restoring_a_backup_does_not_share_mutable_collections()
    {
        var current = new DockSettings();
        var incoming = PortableBackupFixture();
        SettingsBackup.Apply(current, incoming);
        incoming.Notes.Clear();
        Assert.Single(current.Notes);
    }

    [Fact]
    public void Rejects_foreign_backup_formats() =>
        Assert.Throws<InvalidDataException>(() =>
            SettingsBackup.Read("""{"Format":"Other","Version":1,"Settings":{}}""")
        );

    [Fact]
    public void Rejects_oversize_backups_before_parsing() =>
        Assert.Throws<InvalidDataException>(() =>
            SettingsBackup.Read(new string(' ', SettingsBackup.MaxBytes + 1))
        );

    static DockSettings WeatherCacheFixture()
    {
        var cachePlace = new WeatherLocation("Fixture", "Test", 1, 2);
        return new DockSettings
        {
            WeatherLocation = cachePlace,
            WeatherCache = new(cachePlace, new(12, 8, 15, 0, true, DateTimeOffset.UnixEpoch)),
        };
    }

    [Fact]
    public void Round_trips_weather_cache()
    {
        var cachedRestored = JsonSerializer.Deserialize<DockSettings>(
            JsonSerializer.Serialize(WeatherCacheFixture())
        )!;
        cachedRestored.Normalize();
        Assert.True(
            cachedRestored.WeatherCache?.Reading.Temperature == 12,
            "Last weather reading survives restart with its original timestamp"
        );
    }

    [Fact]
    public void Discards_weather_cached_for_a_different_location()
    {
        var settings = WeatherCacheFixture();
        settings.WeatherLocation = settings.WeatherLocation! with { Latitude = 3 };
        settings.Normalize();
        Assert.Null(settings.WeatherCache);
    }

    [Fact]
    public void Legacy_preferences_keep_content_and_receive_safe_defaults()
    {
        var oldPreferences = JsonSerializer.Deserialize<DockSettings>(
            """{"Version":2,"Widgets":["clock"],"Note":"existing"}"""
        )!;
        oldPreferences.Normalize();
        Assert.True(
            oldPreferences.Note == "existing"
                && !oldPreferences.AutoHide
                && oldPreferences.HideInFullscreen
                && oldPreferences.TimerSeconds == 300,
            "Older settings retain content and receive safe defaults"
        );
    }

    [Theory]
    [InlineData(double.NaN, 4)]
    [InlineData(double.PositiveInfinity, 4)]
    public void Nonfinite_widget_spacing_uses_the_default(double input, double expected)
    {
        var settings = new DockSettings { WidgetSpacing = input };
        settings.Normalize();
        Assert.Equal(expected, settings.WidgetSpacing);
    }

    [Fact]
    public void Unsupported_width_uses_automatic_layout()
    {
        var settings = new DockSettings { WidthPercent = 42 };
        settings.Normalize();
        Assert.Equal(0, settings.WidthPercent);
    }

    [Fact]
    public void Negative_edge_distance_is_clamped_to_zero()
    {
        var settings = new DockSettings { EdgeDistance = -500 };
        settings.Normalize();
        Assert.Equal(0, settings.EdgeDistance);
    }

    [Fact]
    public void Nonfinite_magnification_uses_the_default()
    {
        var settings = new DockSettings { Magnification = double.PositiveInfinity };
        settings.Normalize();
        Assert.Equal(1.18, settings.Magnification);
    }

    [Fact]
    public void Unknown_timezone_uses_utc()
    {
        var settings = new DockSettings { WorldTimeZone = "not-a-zone" };
        settings.Normalize();
        Assert.Equal("UTC", settings.WorldTimeZone);
    }

    [Fact]
    public void Timer_presets_reject_duplicates_and_out_of_range_values()
    {
        var settings = new DockSettings { TimerPresets = [0, 300, 300, 400000] };
        settings.Normalize();
        Assert.Equal(new[] { 300 }, settings.TimerPresets);
    }

    [Fact]
    public void Settings_roundtrip_preserves_content_and_widget_order()
    {
        var settings = new DockSettings
        {
            Widgets = ["claude", "claude", "future-widget", "notes"],
            Theme = JsonSerializer.Deserialize<DockSettings>("{\"Theme\":\"invalid\"}")!.Theme,
            Scale = 99,
            Tasks = [new("one", "Tarea ñ")],
            Note = "Nota €",
        };
        settings.Normalize();
        Assert.True(
            settings.Widgets.SequenceEqual(new[] { "claude", "notes" })
                && settings.Theme == Theme.Glass
                && settings.Scale == 1.25,
            "Normalize unknown widgets, duplicates and preferences"
        );
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var store = new SettingsStore(directory);
        store.Save(settings);
        var restored = store.Load();
        Assert.True(
            restored.Note == "Nota €"
                && restored.Tasks[0].Text == "Tarea ñ"
                && restored.Widgets.SequenceEqual(settings.Widgets),
            "Settings roundtrip retains content and widget order"
        );
    }

    [Fact]
    public void Lists_folders_before_files_and_bounds_previews()
    {
        using var temp = new TemporaryDirectory();
        var folderFixture = temp.Path;
        Directory.CreateDirectory(Path.Combine(folderFixture, "Z Carpeta"));
        File.WriteAllText(Path.Combine(folderFixture, "A archivo.txt"), "fixture");
        File.WriteAllText(Path.Combine(folderFixture, "B archivo.txt"), "fixture");
        var folderListing = FolderBrowser.Read(folderFixture);
        Assert.True(
            folderListing.Entries.Count == 3
                && folderListing.Entries[0].Directory
                && folderListing.Entries[1].Name == "A archivo.txt",
            "Folder preview keeps directories first and sorts file names without changing files"
        );
        Assert.True(
            FolderBrowser.Read(folderFixture, 1) is { Truncated: true, Entries.Count: 1 },
            "Folder preview bounds large listings and reports a partial view"
        );
        Assert.True(
            FolderBrowser.Read(Path.Combine(folderFixture, "Z Carpeta")).Entries.Count == 0,
            "An empty folder has an explicit empty listing"
        );
    }

    [Fact]
    public void Backups_preserve_folder_shortcuts_and_legacy_shortcuts_stay_regular()
    {
        using var temp = new TemporaryDirectory();
        var folderSettings = new DockSettings
        {
            Apps = [new("folder", "Mi carpeta", temp.Path, Folder: true)],
        };
        Assert.True(
            SettingsBackup
                .Read(SettingsBackup.Export(folderSettings))
                .Settings.Apps.Single()
                .Folder,
            "Portable backup retains the folder shortcut type"
        );
        Assert.True(
            JsonSerializer.Deserialize<AppShortcut>(
                "{\"Id\":\"old\",\"Name\":\"Anterior\",\"Target\":\"test.exe\"}"
            )
                is { Folder: false },
            "Existing application shortcuts remain applications when the folder field is absent"
        );
    }

    [Fact]
    public void Recovers_corrupt_settings_and_keeps_the_damaged_file()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var store = new SettingsStore(directory);
        store.Save(new DockSettings());
        var recoveryDirectory = Path.Combine(directory, "recovery");
        var recoveryStore = new SettingsStore(recoveryDirectory);
        recoveryStore.Save(new DockSettings { Note = "Keep this", MonitorId = "preferred-screen" });
        recoveryStore.Save(new DockSettings { Note = "Second version" });
        File.WriteAllText(Path.Combine(recoveryDirectory, "dock.json"), "damaged");
        var recovered = recoveryStore.Load();
        Assert.True(
            recovered.Note == "Keep this"
                && recovered.MonitorId == "preferred-screen"
                && recoveryStore.Warning != null,
            "Corrupt primary settings recover the previous valid data and monitor preference"
        );
        recoveryStore.Save(recovered);
        Assert.True(
            File.ReadAllText(Directory.GetFiles(recoveryDirectory, "*.backup-*").Single())
                == "damaged"
                && recoveryStore.Load().Note == "Keep this",
            "Recovery preserves the damaged original and writes valid settings atomically"
        );
        File.WriteAllText(Path.Combine(directory, "dock.json"), "broken-json");
        var restored = store.Load();
        Assert.True(
            store.Warning != null && restored.Version == 2,
            "Corrupt settings handled explicitly"
        );
        store.Save(restored);
        Assert.True(
            Directory.GetFiles(directory, "*.backup-*").Length == 1,
            "Corrupt settings preserved before replacement"
        );
    }

    [Fact]
    public void Backup_restore_preserves_connections_and_can_be_undone()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var transactionalStore = new SettingsStore(Path.Combine(directory, "restore-transaction"));
        var transactionalCurrent = new DockSettings
        {
            Note = "Original state",
            ClaudeSource = ClaudeSource.Desktop,
            ClaudeDesktopDirect = true,
            CodexEnabled = true,
            MonitorId = "saved-screen",
            Tasks = [new("keep", "Original task")],
        };
        transactionalCurrent.Normalize();
        transactionalStore.Save(transactionalCurrent);
        var transactionalIncoming = new DockSettings
        {
            Note = "Incoming state",
            ClaudeSource = ClaudeSource.Off,
            ClaudeDesktopDirect = false,
            CodexEnabled = false,
            Tasks = [new("restored", "Restored task")],
        };
        transactionalIncoming.Normalize();
        if (OperatingSystem.IsWindows())
        {
            using (
                var heldConfig = new FileStream(
                    Path.Combine(transactionalStore.DirectoryPath, "dock.json"),
                    FileMode.Open,
                    FileAccess.Read,
                    FileShare.Read
                )
            )
            {
                try
                {
                    SettingsBackup.RestoreToStore(
                        transactionalStore,
                        transactionalCurrent,
                        transactionalIncoming
                    );
                    Assert.Fail("Locked restore commit should fail");
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    Assert.True(
                        transactionalCurrent.Note == "Original state"
                            && transactionalCurrent.Tasks.Single().Id == "keep",
                        "A failed backup commit cannot replace the live task and note collections"
                    );
                }
            }
            Assert.True(
                transactionalStore.Load().Note == "Original state",
                "A failed backup commit leaves the previous settings file intact"
            );
        }
        string recoveryCopy = SettingsBackup.RestoreToStore(
            transactionalStore,
            transactionalCurrent,
            transactionalIncoming
        );
        Assert.True(
            transactionalCurrent.Note == "Incoming state"
                && transactionalStore.Load().Tasks.Single().Id == "restored"
                && transactionalCurrent.ClaudeDesktopDirect
                && transactionalCurrent.CodexEnabled,
            "Backup commit updates disk and live data together while preserving local account connections"
        );
        var beforeRestore = SettingsBackup.Read(File.ReadAllText(recoveryCopy));
        Assert.True(
            beforeRestore.Settings.Note == "Original state"
                && beforeRestore.Settings.Tasks.Single().Id == "keep",
            "Restore creates a readable recovery copy before replacing the settings file"
        );
        SettingsBackup.RestoreToStore(
            transactionalStore,
            transactionalCurrent,
            beforeRestore.Settings
        );
        Assert.True(
            transactionalStore.Load().Note == "Original state"
                && transactionalCurrent.Tasks.Single().Id == "keep",
            "The automatically saved pre-restore copy can undo a restoration"
        );
    }

    [Fact]
    public async Task Missing_bridge_cache_stays_disconnected()
    {
        using var temp = new TemporaryDirectory();
        var empty = await new ClaudeFileProvider(temp.Path).RefreshAsync(
            TestContext.Current.CancellationToken
        );
        Assert.Equal(ConnectionState.Disconnected, empty.State);
    }

    [Fact]
    public async Task Desktop_history_handles_missing_partial_and_oversized_files()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var desktopNow = DateTimeOffset.FromUnixTimeMilliseconds(1794823200000);
        string DesktopFixture(object[] samples, object? version = null) =>
            JsonSerializer.Serialize(new { version = version ?? (object)2, samples });
        var desktopSample = new
        {
            t = desktopNow.AddMinutes(-2).ToUnixTimeMilliseconds(),
            org = "fixture-org",
            u = new { fh = 0, sd = 60 },
        };
        var desktopPath = Path.Combine(directory, "plan-usage-history.json");
        Assert.True(
            (
                await new ClaudeDesktopProvider(desktopPath).RefreshAsync(
                    TestContext.Current.CancellationToken
                )
            )
                .Windows
                .Count == 0,
            "Missing Desktop history is handled without reading any other session files"
        );
        await File.WriteAllTextAsync(desktopPath, "{broken", TestContext.Current.CancellationToken);
        Assert.True(
            (
                await new ClaudeDesktopProvider(desktopPath).RefreshAsync(
                    TestContext.Current.CancellationToken
                )
            ).State == ConnectionState.Error,
            "A partial Desktop history write returns a recoverable read error"
        );
        await File.WriteAllTextAsync(
            desktopPath,
            DesktopFixture([desktopSample]),
            TestContext.Current.CancellationToken
        );
        Assert.True(
            (
                await new ClaudeDesktopProvider(desktopPath).RefreshAsync(
                    TestContext.Current.CancellationToken
                )
            )
                .Windows
                .Count == 2,
            "Desktop reader recovers after a partial history write is completed"
        );
        await File.WriteAllTextAsync(
            desktopPath,
            new string(' ', ClaudeDesktopProvider.MaxBytes + 1),
            TestContext.Current.CancellationToken
        );
        Assert.True(
            (
                await new ClaudeDesktopProvider(desktopPath).RefreshAsync(
                    TestContext.Current.CancellationToken
                )
            )
                .Windows
                .Count == 0,
            "Desktop reader bounds file size before parsing"
        );
    }

    [Fact]
    public void Does_not_rewrite_identical_settings()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var dedupStore = new SettingsStore(Path.Combine(directory, "dedup-store"));
        var dedupSettings = new DockSettings { Note = "Keep this value" };
        dedupStore.Save(dedupSettings);
        string dedupPath = Path.Combine(dedupStore.DirectoryPath, "dock.json");
        var fixedWriteTime = DateTime.UtcNow.AddDays(-1);
        File.SetLastWriteTimeUtc(dedupPath, fixedWriteTime);
        var observedWriteTime = File.GetLastWriteTimeUtc(dedupPath);
        dedupStore.Save(dedupSettings);
        Assert.True(
            File.GetLastWriteTimeUtc(dedupPath) == observedWriteTime
                && !File.Exists(dedupPath + ".previous"),
            "An unchanged save does not rewrite settings or rotate the recovery file"
        );
        dedupSettings.Note = "Changed value";
        dedupStore.Save(dedupSettings);
        Assert.True(
            dedupStore.Load().Note == "Changed value"
                && JsonSerializer
                    .Deserialize<DockSettings>(File.ReadAllText(dedupPath + ".previous"))!
                    .Note == "Keep this value",
            "A real change is committed and preserves the prior settings after save deduplication"
        );
    }
}
