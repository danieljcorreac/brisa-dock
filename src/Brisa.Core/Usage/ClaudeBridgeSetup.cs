using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Brisa.Core;

/// <summary>
/// The Claude Code <c>statusLine</c> configuration that runs the bundled bridge. The snippet is
/// shown to people and pasted into <c>.claude/settings.json</c>, so quotes inside the command
/// read as <c>\"</c> instead of a six-character Unicode escape, and non-ASCII path characters
/// stay as written;
/// the result is still valid JSON.
/// </summary>
public static class ClaudeBridgeSetup
{
    static readonly JsonSerializerOptions readable = Freeze(
        new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }
    );

    /// <summary>The command line: the bridge path and data directory, quoted, with forward slashes.</summary>
    public static string Command(string bridgePath, string dataDirectory) =>
        $"\"{bridgePath.Replace('\\', '/')}\" --data-dir \"{dataDirectory.Replace('\\', '/')}\"";

    /// <summary>The indented <c>statusLine</c> object to add to Claude Code's settings.</summary>
    public static string StatusLineSnippet(string bridgePath, string dataDirectory) =>
        JsonSerializer.Serialize(
            new
            {
                statusLine = new { type = "command", command = Command(bridgePath, dataDirectory) },
            },
            readable
        );

    static JsonSerializerOptions Freeze(JsonSerializerOptions options)
    {
        options.TypeInfoResolver = new DefaultJsonTypeInfoResolver();
        options.MakeReadOnly();
        return options;
    }
}
