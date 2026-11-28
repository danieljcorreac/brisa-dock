using System.Text.Json;
using System.Text.Json.Serialization;

namespace Brisa.Core;

public enum Edge
{
    Bottom,
    Top,
}

public enum Theme
{
    Glass,
    Midnight,
    Light,
}

public enum Material
{
    Auto,
    Solid,
    Translucent,
}

public enum ClaudeSource
{
    Code,
    Desktop,
    Off,
}

internal sealed class DockSettingConverter<T> : JsonConverter<T>
    where T : struct, Enum
{
    static readonly Dictionary<string, T> Values = Enum.GetValues<T>()
        .ToDictionary(value => value.ToString().ToLowerInvariant(), StringComparer.Ordinal);

    public override bool HandleNull => true;

    public override T Read(
        ref Utf8JsonReader reader,
        Type typeToConvert,
        JsonSerializerOptions options
    )
    {
        return reader.TokenType switch
        {
            JsonTokenType.Null => default,
            JsonTokenType.String => Values.GetValueOrDefault(reader.GetString()!),
            _ => throw new JsonException($"Expected a string for {typeof(T).Name}."),
        };
    }

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options)
    {
        if (!Enum.IsDefined(value))
            throw new JsonException($"Invalid {typeof(T).Name} value.");
        writer.WriteStringValue(value.ToString().ToLowerInvariant());
    }
}
