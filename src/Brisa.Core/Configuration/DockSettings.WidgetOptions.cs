using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brisa.Core;

public partial class DockSettings
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public JsonElement? WidgetOptions { get; set; }

    public T GetWidgetOptions<T>(string id, T fallback, Func<T, bool>? isValid = null)
    {
        if (
            WidgetOptions is not { ValueKind: JsonValueKind.Object } options
            || !options.TryGetProperty(id, out var item)
        )
            return fallback;
        try
        {
            var value = item.Deserialize<T>();
            return value is not null && (isValid?.Invoke(value) ?? true) ? value : fallback;
        }
        catch (JsonException)
        {
            // An invalid widget entry must not prevent the rest of the dock settings from loading.
            return fallback;
        }
    }

    public void SetWidgetOptions<T>(string id, T value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        var options = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        if (WidgetOptions is { ValueKind: JsonValueKind.Object } existing)
            foreach (var entry in existing.EnumerateObject())
                options[entry.Name] = entry.Value;
        options[id] = JsonSerializer.SerializeToElement(value);
        WidgetOptions = JsonSerializer.SerializeToElement(options);
    }
}
