using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;

if (args.FirstOrDefault() == "github-update-probe")
{
    using var client = new GitHubUpdates();
    var release = await client.CheckAsync(Version.Parse(args[1]), CancellationToken.None);
    string? package =
        release == null || args.Length < 3
            ? null
            : await client.DownloadAsync(release, args[2], CancellationToken.None);
    Console.WriteLine(
        JsonSerializer.Serialize(
            new
            {
                Available = release != null,
                release?.Version,
                Package = package,
            }
        )
    );
    return 0;
}
if (args.Contains("desktop-direct-probe"))
{
    var direct = await new ClaudeDesktopDirectProvider(
        null,
        Brisa.Platform.ClaudeDesktopSessionReader.Read
    ).RefreshAsync(CancellationToken.None);
    Console.WriteLine(
        JsonSerializer.Serialize(
            new
            {
                direct.State,
                Message = Brisa.WinUI.UsageNoticeText.Describe(direct),
                direct.Source,
                direct.UpdatedAt,
                direct.Windows,
            }
        )
    );
    return direct.State == ConnectionState.Connected ? 0 : 1;
}
if (args.Contains("codex-probe"))
{
    var codex = await new CodexUsageProvider(args.Length > 1 ? args[1] : null).RefreshAsync(
        CancellationToken.None
    );
    Console.WriteLine(
        JsonSerializer.Serialize(
            new
            {
                codex.State,
                codex.Source,
                codex.Windows,
            }
        )
    );
    return codex.State == ConnectionState.Connected ? 0 : 1;
}
if (args.Contains("desktop-probe"))
{
    var desktop = await new ClaudeDesktopProvider().RefreshAsync(CancellationToken.None);
    Console.WriteLine(
        JsonSerializer.Serialize(
            new
            {
                desktop.State,
                desktop.Source,
                desktop.UpdatedAt,
                desktop.Windows,
            }
        )
    );
    return desktop.State is ConnectionState.Connected or ConnectionState.Stale ? 0 : 1;
}
if (args.Contains("app-server"))
{
    for (int i = 0; i < 512; i++)
        Console.Error.Write(new string('x', 4096));
    bool initialized = false;
    while (Console.ReadLine() is string line)
    {
        using var request = JsonDocument.Parse(line);
        var root = request.RootElement;
        string? method = root.GetProperty("method").GetString();
        if (method == "initialize")
        {
            if (
                Environment.GetEnvironmentVariable("BRISA_TEST_CODEX_VERSION") is { } expected
                && root.GetProperty("params")
                    .GetProperty("clientInfo")
                    .GetProperty("version")
                    .GetString() != expected
            )
                return 3;
            Console.WriteLine("{\"id\":1,\"result\":{}}");
        }
        else if (method == "initialized")
            initialized = true;
        else if (method == "account/rateLimits/read" && initialized)
        {
            switch (Environment.GetEnvironmentVariable("BRISA_TEST_CODEX_REPLY"))
            {
                case "error":
                    Console.WriteLine(
                        "{\"id\":2,\"error\":{\"code\":-32001,\"message\":\"Session expired fixture\"}}"
                    );
                    break;
                case "malformed":
                    Console.WriteLine("{invalid-json");
                    break;
                case "exit":
                    return 0;
                default:
                    Console.WriteLine(
                        "{\"id\":2,\"result\":{\"rateLimits\":{\"primary\":{\"usedPercent\":37,\"windowDurationMins\":300,\"resetsAt\":"
                            + DateTimeOffset.Now.AddHours(3).ToUnixTimeSeconds()
                            + "}}}}"
                    );
                    break;
            }
        }
        else
            return 2;
    }
    return 0;
}

Console.Error.WriteLine("Specify a probe mode or run the Brisa.Tests project for the Core suite.");
return 2;
