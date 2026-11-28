using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Brisa.Tests;

internal static class ReleaseTestFixture
{
    public static MemoryStream ArchiveFixture(
        string? extra = null,
        bool damaged = false,
        bool duplicate = false
    )
    {
        var memory = new MemoryStream();
        using (
            var zip = new System.IO.Compression.ZipArchive(
                memory,
                System.IO.Compression.ZipArchiveMode.Create,
                true
            )
        )
        {
            var payloads = new Dictionary<string, string>
            {
                ["BrisaDock.exe"] = "inert fixture",
                ["maintenance/Install-Brisa.ps1"] = "inert installer fixture",
            };
            if (extra != null && extra != "unlisted.txt")
                payloads.Add(extra, "extra");
            foreach (var pair in payloads)
            {
                using var writer = new StreamWriter(zip.CreateEntry(pair.Key).Open());
                writer.Write(damaged && pair.Key == "BrisaDock.exe" ? "altered" : pair.Value);
            }
            if (extra == "unlisted.txt")
            {
                using var writer = new StreamWriter(zip.CreateEntry(extra).Open());
                writer.Write("extra");
            }
            if (duplicate)
            {
                using var writer = new StreamWriter(zip.CreateEntry("BRISADOCK.exe").Open());
                writer.Write("duplicate");
            }
            using var manifest = new StreamWriter(zip.CreateEntry("brisa-package.json").Open());
            manifest.Write(
                JsonSerializer.Serialize(
                    new
                    {
                        Product = "Brisa Dock",
                        Format = 1,
                        Platform = "win-x64",
                        Version = "1.2.3",
                        Files = payloads.Keys.ToArray(),
                        Hashes = payloads.ToDictionary(
                            p => p.Key,
                            p =>
                                Convert.ToHexString(
                                    SHA256.HashData(Encoding.UTF8.GetBytes(p.Value))
                                )
                        ),
                    }
                )
            );
        }
        memory.Position = 0;
        return memory;
    }

    public static string Metadata(
        string hash,
        bool draft = false,
        bool prerelease = false,
        string tag = "v9.8.7",
        string name = "Brisa-9.8.7-win-x64.zip",
        long? size = null
    ) =>
        JsonSerializer.Serialize(
            new
            {
                tag_name = tag,
                draft,
                prerelease,
                body = "Release fixture",
                assets = new[]
                {
                    new
                    {
                        id = 123L,
                        name,
                        state = "uploaded",
                        size = size ?? Package.Length,
                        digest = hash,
                    },
                },
            }
        );

    public static byte[] Package { get; } = CreatePackage();
    public static string Digest { get; } =
        "sha256:" + Convert.ToHexString(SHA256.HashData(Package)).ToLowerInvariant();

    static byte[] CreatePackage()
    {
        using var stream = ArchiveFixture();
        return stream.ToArray();
    }
}
