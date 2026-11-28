using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Brisa.Core;

public static class SharedJsonOptions
{
    public static JsonSerializerOptions Indented { get; } = Freeze(new() { WriteIndented = true });
    public static JsonSerializerOptions CaseInsensitive { get; } =
        Freeze(new() { PropertyNameCaseInsensitive = true });
    public static JsonSerializerOptions WithFields { get; } =
        Freeze(new() { IncludeFields = true });

    static JsonSerializerOptions Freeze(JsonSerializerOptions options)
    {
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        options.MakeReadOnly();
        return options;
    }
}
