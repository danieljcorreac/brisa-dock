using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Brisa.Core;

public class SettingsStore(string directory)
{
    public const string CacheFileName = "dock-cache.json";
    static readonly JsonSerializerOptions cacheOptions = new() { WriteIndented = true };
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
    public string? Warning { get; private set; }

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
                value.Normalize();
                lastSerialized = input;
                return value;
            }
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Warning =
                "Los ajustes guardados no se pudieron leer. Se conservará una copia antes de guardar cambios.";
            try
            {
                var previous = JsonSerializer.Deserialize<DockSettings>(
                    File.ReadAllText(path + ".previous")
                );
                if (previous != null)
                {
                    LoadCache(previous);
                    previous.Normalize();
                    Warning =
                        "Se recuperó la última copia de tus ajustes. El archivo dañado se conservará antes de guardar.";
                    return previous;
                }
            }
            catch (Exception fallback)
                when (fallback is IOException or JsonException or UnauthorizedAccessException) { }
        }
        var defaults = new DockSettings();
        LoadCache(defaults);
        defaults.Normalize();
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
            settings.WeatherCache = cache.WeatherCache;
            settings.QuotaHistory = cache.QuotaHistory ?? [];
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
            ReportCacheError(error);
            settings.WeatherCache = null;
            settings.QuotaHistory = [];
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

    static void ReportCacheError(Exception error) =>
        System.Diagnostics.Trace.TraceWarning("Settings cache: {0}", error.GetType().Name);

    public void Save(DockSettings settings) => SaveSerialized(Serialize(settings));

    internal sealed record Snapshot(string Settings, string Cache);

    internal static Snapshot Serialize(DockSettings settings) =>
        new(JsonSerializer.Serialize(settings, settingsOptions), SerializeCache(settings));

    static string SerializeCache(DockSettings settings) =>
        JsonSerializer.Serialize(
            new SettingsCache(settings.WeatherCache, settings.QuotaHistory),
            cacheOptions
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
                        + DateTime.Now.ToString("yyyyMMddHHmmssfff")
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
