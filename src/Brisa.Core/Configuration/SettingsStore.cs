using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Brisa.Core;

/// <param name="reportError">
/// Receives a component name and the exception for cache failures that loading recovers from.
/// Callers must record only the exception type.
/// </param>
/// <param name="clock">Time source for backup file names and normalization; defaults to the system clock.</param>
public class SettingsStore(
    string directory,
    Action<string, Exception>? reportError = null,
    TimeProvider? clock = null
)
{
    readonly TimeProvider clock = clock ?? TimeProvider.System;

    public TimeProvider Clock => clock;
    public const string CacheFileName = "dock-cache.json";
    static readonly JsonSerializerOptions settingsOptions = new()
    {
        WriteIndented = true,
        TypeInfoResolver = new DefaultJsonTypeInfoResolver
        {
            Modifiers =
            {
                info =>
                {
                    if (info.Type == typeof(DockSettings))
                        foreach (var property in info.Properties)
                            if (
                                property.Name
                                is nameof(DockSettings.QuotaHistory)
                                    or nameof(DockSettings.WeatherCache)
                            )
                                property.ShouldSerialize = static (_, _) => false;
                },
            },
        },
    };

    string? lastSerialized;
    string? lastCache;
    public string DirectoryPath { get; } = Path.GetFullPath(directory);
    public SettingsWarning? Warning { get; private set; }

    public DockSettings Load()
    {
        lastSerialized = null;
        lastCache = null;
        var path = Path.Combine(DirectoryPath, "dock.json");
        try
        {
            if (File.Exists(path))
            {
                var input = File.ReadAllText(path);
                var value = JsonSerializer.Deserialize<DockSettings>(input)
                    ?? throw new JsonException();
                LoadCache(value);
                value.Normalize(clock);
                lastSerialized = input;
                return value;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Warning = SettingsWarning.Unreadable;
            try
            {
                var previous = JsonSerializer.Deserialize<DockSettings>(
                    File.ReadAllText(path + ".previous")
                );
                if (previous != null)
                {
                    LoadCache(previous);
                    previous.Normalize(clock);
                    Warning = SettingsWarning.RecoveredPrevious;
                    return previous;
                }
            }
            catch (Exception fallback)
                when (fallback is IOException or JsonException or UnauthorizedAccessException) { }
        }
        var defaults = new DockSettings();
        LoadCache(defaults);
        defaults.Normalize(clock);
        return defaults;
    }

    void LoadCache(DockSettings settings)
    {
        var path = Path.Combine(DirectoryPath, CacheFileName);
        bool existing = true;
        try
        {
            var input = File.ReadAllText(path);
            var cache = JsonSerializer.Deserialize<SettingsCache>(input)
                ?? throw new JsonException();
            // Only an older version writes these fields into dock.json. After a rollback it may
            // hold samples newer than the sidecar, so merge both instead of replacing.
            settings.WeatherCache = MergeWeather(
                settings.WeatherLocation,
                settings.WeatherCache,
                cache.WeatherCache
            );
            settings.QuotaHistory = MergeHistory(settings.QuotaHistory, cache.QuotaHistory);
            lastCache = input;
        }
        catch (FileNotFoundException)
        {
            existing = false;
        }
        catch (DirectoryNotFoundException)
        {
            existing = false;
        }
        catch (Exception error)
            when (error is JsonException or IOException or UnauthorizedAccessException)
        {
            // Without a readable sidecar, values that an older version left in dock.json are the
            // only copy; keep them. A current dock.json carries neither field.
            ReportCacheError(error);
        }
        if (!existing && (settings.WeatherCache != null || settings.QuotaHistory is { Count: > 0 }))
        {
            try
            {
                SaveCache(SerializeCache(settings));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // The original dock file keeps the legacy values until a later save succeeds.
                ReportCacheError(error);
            }
        }
    }

    internal static List<QuotaSample> MergeHistory(
        List<QuotaSample>? legacy,
        List<QuotaSample>? cached
    )
    {
        if (legacy is not { Count: > 0 })
            return cached ?? [];
        // Records compare every field, so identical samples written by both versions collapse.
        // The stable sort keeps the sidecar first among equal timestamps; Normalize applies the limit.
        return (cached ?? [])
            .Concat(legacy)
            .Where(sample => sample != null)
            .Distinct()
            .OrderBy(sample => sample.At)
            .ToList();
    }

    internal static WeatherCache? MergeWeather(
        WeatherLocation? location,
        WeatherCache? legacy,
        WeatherCache? cached
    )
    {
        if (legacy == null)
            return cached;
        if (cached == null)
            return legacy;
        bool Usable(WeatherCache value) =>
            value.Location != null && value.Reading != null && value.Location == location;
        if (Usable(legacy) != Usable(cached))
            return Usable(legacy) ? legacy : cached;
        if (!Usable(legacy))
            return cached;
        return legacy.Reading.UpdatedAt > cached.Reading.UpdatedAt ? legacy : cached;
    }

    void ReportCacheError(Exception error)
    {
        // Only the exception type is recorded; its message may contain local paths.
        if (reportError != null)
            reportError("settings-cache", error);
        else
            System.Diagnostics.Trace.TraceWarning("Settings cache: {0}", error.GetType().Name);
    }

    public void Save(DockSettings settings) => SaveSerialized(Serialize(settings));

    internal sealed record Snapshot(string Settings, string Cache);

    internal static Snapshot Serialize(DockSettings settings) =>
        new(JsonSerializer.Serialize(settings, settingsOptions), SerializeCache(settings));

    static string SerializeCache(DockSettings settings) =>
        JsonSerializer.Serialize(
            new SettingsCache(settings.WeatherCache, settings.QuotaHistory),
            SharedJsonOptions.Indented
        );

    sealed record SettingsCache(WeatherCache? WeatherCache, List<QuotaSample>? QuotaHistory);

    void SaveCache(string serialized)
    {
        var path = Path.Combine(DirectoryPath, CacheFileName);
        if (lastCache == serialized && File.Exists(path))
            return;
        WriteAtomic(path, serialized);
        lastCache = serialized;
    }

    internal void SaveSerialized(Snapshot snapshot)
    {
        Directory.CreateDirectory(DirectoryPath);
        SaveCache(snapshot.Cache);
        string serialized = snapshot.Settings;
        var path = Path.Combine(DirectoryPath, "dock.json");
        if (File.Exists(path))
        {
            if (Warning == null && lastSerialized == serialized)
                return;
            if (Warning != null)
                File.Copy(
                    path,
                    path
                        + ".backup-"
                        + clock.GetLocalNow().DateTime.ToString("yyyyMMddHHmmssfff")
                        + "-"
                        + Guid.NewGuid().ToString("N")[..8]
                );
            else
                File.Copy(path, path + ".previous", true);
        }
        WriteAtomic(path, serialized);
        lastSerialized = serialized;
        Warning = null;
    }

    static void WriteAtomic(string path, string serialized)
    {
        var temp = path + ".tmp";
        File.WriteAllText(temp, serialized);
        File.Move(temp, path, true);
    }
}
