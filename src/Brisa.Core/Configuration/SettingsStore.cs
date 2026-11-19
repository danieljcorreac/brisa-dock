using System.Text.Json;

namespace Brisa.Core;

public class SettingsStore(string directory)
{
    string? lastSerialized;
    public string DirectoryPath { get; } = Path.GetFullPath(directory);
    public string? Warning { get; private set; }

    public DockSettings Load()
    {
        lastSerialized = null;
        var path = Path.Combine(DirectoryPath, "dock.json");
        try
        {
            if (File.Exists(path))
            {
                var input = File.ReadAllText(path);
                var value = JsonSerializer.Deserialize<DockSettings>(input)
                    ?? throw new JsonException();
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
                    previous.Normalize();
                    Warning =
                        "Se recuperó la última copia de tus ajustes. El archivo dañado se conservará antes de guardar.";
                    return previous;
                }
            }
            catch (Exception fallback)
                when (fallback is IOException or JsonException or UnauthorizedAccessException) { }
        }
        return new();
    }

    public void Save(DockSettings settings) => SaveSerialized(Serialize(settings));

    internal static string Serialize(DockSettings settings) =>
        JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true });

    internal void SaveSerialized(string serialized)
    {
        Directory.CreateDirectory(DirectoryPath);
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
        var temp = path + ".tmp";
        File.WriteAllText(temp, serialized);
        File.Move(temp, path, true);
        lastSerialized = serialized;
        Warning = null;
    }
}
