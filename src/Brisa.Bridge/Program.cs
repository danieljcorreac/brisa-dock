using System.Text.Json;
using Brisa.Bridge;
using Brisa.Core;

// Claude sends session data on stdin. Persist only quota numbers and timestamps.
try
{
    string directory =
        args.Length == 2 && args[0] == "--data-dir"
            ? args[1]
            : Path.Combine(AppContext.BaseDirectory, "data");
    string raw = await Console.In.ReadToEndAsync();
    using var doc = JsonDocument.Parse(raw);
    var now = TimeProvider.System.GetLocalNow();
    var snapshot = UsageParser.ClaudeStatusLine(doc.RootElement, now);
    Directory.CreateDirectory(directory);
    // Unique temp file also works with multiple Claude sessions writing concurrently.
    string destination = Path.Combine(directory, "claude-usage.json");
    string temp = destination + "." + Guid.NewGuid().ToString("N") + ".tmp";
    await File.WriteAllTextAsync(temp, BridgeCache.Serialize(snapshot, now));
    File.Move(temp, destination, true);
    Console.WriteLine(
        snapshot.Windows.Count > 0
            ? string.Join(" · ", snapshot.Windows.Select(w => $"{w.Label} {w.UsedPercent:0}%"))
            : "Brisa · cuota pendiente"
    );
    return 0;
}
catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
{
    Console.WriteLine("Brisa · cuota no disponible");
    return 0; // A status line must never block Claude Code.
}
