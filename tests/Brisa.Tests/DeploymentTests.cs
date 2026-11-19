using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class DeploymentTests
{
    [Fact]
    public async Task Validates_local_and_remote_release_packages()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        MemoryStream ArchiveFixture(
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
        using (var archiveFixture = ArchiveFixture())
            Assert.True(
                ReleaseArchive.Verify(archiveFixture) is { Version: "1.2.3", FileCount: 2 },
                "Distribution accepts a complete manifest and matching payload"
            );
        foreach (
            var unsafeName in new[]
            {
                "../escape.txt",
                "/absolute.txt",
                "C:/outside.txt",
                "folder/../escape.txt",
                "folder/CON.txt",
                "folder/trailing. ",
                "data/dock.json",
                "qa-data/dock.json",
                "private.key",
                "private.pem",
                "auth.json",
                "credentials.json",
                ".env",
                "unlisted.txt",
            }
        )
        {
            using var archiveFixture = ArchiveFixture(extra: unsafeName);
            try
            {
                ReleaseArchive.Verify(archiveFixture);
                Assert.Fail("Unsafe package must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(
                    true,
                    "Distribution rejects unsafe, private or unlisted payload: " + unsafeName
                );
            }
        }
        using (var archiveFixture = ArchiveFixture(damaged: true))
        {
            try
            {
                ReleaseArchive.Verify(archiveFixture);
                Assert.Fail("Altered payload must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(true, "Distribution rejects content that differs from its manifest");
            }
        }
        using (var archiveFixture = ArchiveFixture(duplicate: true))
        {
            try
            {
                ReleaseArchive.Verify(archiveFixture);
                Assert.Fail("Case duplicate must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(true, "Distribution rejects case-insensitive duplicate paths");
            }
        }
        string extractedFixture = Path.Combine(directory, "extracted-release");
        using (var archiveFixture = ArchiveFixture())
            ReleaseArchive.Extract(archiveFixture, extractedFixture);
        Assert.True(
            File.ReadAllText(Path.Combine(extractedFixture, "BrisaDock.exe")) == "inert fixture",
            "A validated distribution extracts only its declared inert files"
        );
        using (var archiveFixture = ArchiveFixture())
        {
            try
            {
                ReleaseArchive.Extract(archiveFixture, extractedFixture);
                Assert.Fail("Existing extraction destination must fail");
            }
            catch (IOException)
            {
                Assert.True(true, "Distribution extraction cannot overwrite an existing directory");
            }
        }

        // Tray popups follow their Shell anchor, independently of the dock monitor.
        {
            var work = new PreviewRect(0, 0, 1920, 1040);
            var icon = new PreviewRect(1830, 1050, 24, 24);
            var menu = TrayMenuLayout.Fit(work, icon, 1, 286, 390);
            Assert.True(
                menu.X >= 0 && menu.X + menu.Width <= 1920 && menu.Y + menu.Height < icon.Y,
                "Tray menu opens above its icon on the icon monitor"
            );
            var negative = TrayMenuLayout.Fit(
                new(-1600, -300, 1600, 860),
                new(-100, -295, 24, 24),
                1.5,
                286,
                390
            );
            Assert.True(
                negative.X >= -1590 && negative.X + negative.Width <= -10 && negative.Y >= -263,
                "Tray menu handles negative monitor origins, top taskbars and mixed DPI"
            );
            var small = TrayMenuLayout.Fit(new(0, 0, 260, 190), new(250, 190, 24, 24), 2, 286, 500);
            Assert.True(
                small.Width <= 240 && small.Height <= 170 && small.X >= 10 && small.Y >= 10,
                "Tray menu stays inside small work areas instead of following the dock"
            );
            var leftEdge = TrayMenuLayout.Fit(work, new(0, 1040, 20, 20), 1, 286, 390);
            Assert.True(leftEdge.X == 10, "Tray menu clamps at the left screen edge");
            var fallback = TrayMenuLayout.Fit(work, icon, double.NaN, 286, 390);
            Assert.True(
                fallback == menu,
                "Tray menu falls back to a valid scale for invalid DPI input"
            );
        }

        // Remote updates use fixed GitHub endpoints and reject unverifiable release payloads.
        {
            using var fixture = ArchiveFixture();
            byte[] bytes = fixture.ToArray();
            string digest =
                "sha256:" + Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            string Metadata(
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
                                size = size ?? bytes.Length,
                                digest = hash,
                            },
                        },
                    }
                );
            var available = GitHubUpdate.Parse(Metadata(digest), new Version(1, 0, 0));
            Assert.True(
                available is { Version: "9.8.7", AssetId: 123 },
                "A stable release exposes exactly the matching Windows x64 asset"
            );
            Assert.True(
                GitHubUpdate.Parse(Metadata(digest), new Version(9, 8, 7, 0)) == null,
                "Remote checking normalizes the installed four-part version"
            );
            Assert.True(
                GitHubUpdate.Parse(Metadata(digest), new Version(10, 0, 0)) == null,
                "Remote checking never offers a downgrade"
            );
            Assert.True(
                GitHubUpdate.Parse(Metadata(digest, draft: true), new Version(1, 0, 0)) == null
                    && GitHubUpdate.Parse(Metadata(digest, prerelease: true), new Version(1, 0, 0))
                        == null,
                "Draft and prerelease versions are never offered automatically"
            );
            foreach (
                string invalid in new[]
                {
                    Metadata(""),
                    Metadata(digest, tag: "v9.8.7-beta"),
                    Metadata(digest, name: "Other.exe"),
                    Metadata(digest, size: 268435457),
                    "{}",
                    "[]",
                }
            )
            {
                try
                {
                    GitHubUpdate.Parse(invalid, new Version(1, 0, 0));
                    Assert.Fail("Invalid release must fail");
                }
                catch (InvalidDataException)
                {
                    Assert.True(
                        true,
                        "Remote checking rejects malformed or unverifiable release metadata"
                    );
                }
            }
            using var http = new HttpClient(
                new QuotaTestHttpHandler(request =>
                {
                    Assert.True(
                        request.RequestUri!.AbsoluteUri
                            == "https://api.github.com/repos/danieljcorreac/brisa-dock/releases/latest"
                            && request.Headers.Authorization == null,
                        "Public release checking uses only the fixed repository without credentials"
                    );
                    return new(HttpStatusCode.OK) { Content = new StringContent(Metadata(digest)) };
                })
            );
            using var publicUpdates = new GitHubUpdates(http);
            Assert.True(
                await publicUpdates.CheckAsync(
                    new Version(1, 0, 0),
                    TestContext.Current.CancellationToken
                ) != null,
                "Public update metadata works without GitHub CLI"
            );
            using var unavailableHttp = new HttpClient(
                new QuotaTestHttpHandler(_ => new(HttpStatusCode.NotFound))
            );
            using var unavailableUpdates = new GitHubUpdates(unavailableHttp);
            try
            {
                await unavailableUpdates.CheckAsync(
                    new Version(1, 0, 0),
                    TestContext.Current.CancellationToken
                );
                Assert.Fail("Unavailable release must fail clearly");
            }
            catch (IOException error)
            {
                Assert.True(
                    !error.Message.Contains("CLI", StringComparison.Ordinal),
                    "An unavailable public release never asks for CLI authentication"
                );
            }
            using var limitedHttp = new HttpClient(
                new QuotaTestHttpHandler(_ =>
                {
                    var response = new HttpResponseMessage(HttpStatusCode.Forbidden);
                    response.Headers.Add("X-RateLimit-Remaining", "0");
                    return response;
                })
            );
            using var limitedUpdates = new GitHubUpdates(limitedHttp);
            try
            {
                await limitedUpdates.CheckAsync(
                    new Version(1, 0, 0),
                    TestContext.Current.CancellationToken
                );
                Assert.Fail("Rate-limited release query must fail clearly");
            }
            catch (IOException error)
            {
                Assert.True(
                    error.Message.Contains("temporalmente", StringComparison.Ordinal),
                    "Public API rate limits produce a retry-later message instead of an authentication flow"
                );
            }
            using var oversizedHttp = new HttpClient(
                new QuotaTestHttpHandler(_ =>
                    new(HttpStatusCode.OK) { Content = new ByteArrayContent(new byte[2097153]) }
                )
            );
            using var oversizedUpdates = new GitHubUpdates(oversizedHttp);
            try
            {
                await oversizedUpdates.CheckAsync(
                    new Version(1, 0, 0),
                    TestContext.Current.CancellationToken
                );
                Assert.Fail("Oversized release metadata must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(
                    true,
                    "Anonymous metadata downloads enforce their size limit before parsing"
                );
            }
            using var binaryHttp = new HttpClient(
                new QuotaTestHttpHandler(request =>
                {
                    Assert.True(
                        request.RequestUri!.AbsolutePath.EndsWith(
                            "/releases/assets/123",
                            StringComparison.Ordinal
                        )
                            && request.Headers.Authorization == null,
                        "Anonymous asset download uses the fixed repository and verified asset identifier without credentials"
                    );
                    return new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };
                })
            );
            using var downloads = new GitHubUpdates(binaryHttp);
            // ArchiveFixture's own version is authoritative; a different release tag must be rejected.
            try
            {
                await downloads.DownloadAsync(
                    available!,
                    Path.Combine(directory, "remote-mismatch"),
                    TestContext.Current.CancellationToken
                );
                Assert.Fail("Mismatched package must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(
                    !Directory
                        .EnumerateFileSystemEntries(Path.Combine(directory, "remote-mismatch"))
                        .Any(),
                    "Mismatched archive versions are rejected and their temporary files removed"
                );
            }
            using var versionStream = new MemoryStream(bytes);
            string fixtureVersion = ReleaseArchive.Verify(versionStream).Version;
            string source = await downloads.DownloadAsync(
                available! with
                {
                    Version = fixtureVersion,
                },
                Path.Combine(directory, "remote-valid"),
                TestContext.Current.CancellationToken
            );
            Assert.True(
                File.ReadAllText(Path.Combine(source, "BrisaDock.exe")) == "inert fixture",
                "A matching GitHub digest and archive version extract a verified inert update"
            );
            try
            {
                using var broken = new MemoryStream(bytes[..^1]);
                available!.Verify(broken);
                Assert.Fail("Truncated download must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(true, "Remote checking rejects truncated downloads before extraction");
            }
            try
            {
                using var altered = new MemoryStream(bytes);
                (available! with { Sha256 = new string('0', 64) }).Verify(altered);
                Assert.Fail("Changed digest must fail");
            }
            catch (InvalidDataException)
            {
                Assert.True(true, "Remote checking rejects a mismatched GitHub SHA-256 digest");
            }
        }
    }
}
