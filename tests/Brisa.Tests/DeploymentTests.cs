using System.Net;
using Brisa.Core;
using Brisa.WinUI;
using Xunit;
using static Brisa.Tests.ReleaseTestFixture;

namespace Brisa.Tests;

public sealed class DeploymentTests
{
    [Fact]
    public void Accepts_a_complete_release_manifest()
    {
        using (var archiveFixture = ArchiveFixture())
            Assert.True(
                ReleaseArchive.Verify(archiveFixture) is { Version: "1.2.3", FileCount: 2 },
                "Distribution accepts a complete manifest and matching payload"
            );
    }

    [Theory]
    [InlineData("../escape.txt")]
    [InlineData("/absolute.txt")]
    [InlineData("C:/outside.txt")]
    [InlineData("folder/../escape.txt")]
    [InlineData("folder/CON.txt")]
    [InlineData("folder/trailing. ")]
    [InlineData("data/dock.json")]
    [InlineData("qa-data/dock.json")]
    [InlineData("private.key")]
    [InlineData("private.pem")]
    [InlineData("auth.json")]
    [InlineData("credentials.json")]
    [InlineData(".env")]
    [InlineData("unlisted.txt")]
    public void Rejects_unsafe_private_or_unlisted_payloads(string unsafeName)
    {
        using var archive = ArchiveFixture(extra: unsafeName);
        Assert.Throws<InvalidDataException>(() => ReleaseArchive.Verify(archive));
    }

    [Fact]
    public void Rejects_altered_payloads()
    {
        using var archive = ArchiveFixture(damaged: true);
        Assert.Throws<InvalidDataException>(() => ReleaseArchive.Verify(archive));
    }

    [Fact]
    public void Rejects_case_insensitive_duplicate_paths()
    {
        using var archive = ArchiveFixture(duplicate: true);
        Assert.Throws<InvalidDataException>(() => ReleaseArchive.Verify(archive));
    }

    [Fact]
    public void Extracts_a_validated_distribution()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        string extractedFixture = Path.Combine(directory, "extracted-release");
        using (var archiveFixture = ArchiveFixture())
            ReleaseArchive.Extract(archiveFixture, extractedFixture);
        Assert.True(
            File.ReadAllText(Path.Combine(extractedFixture, "BrisaDock.exe")) == "inert fixture",
            "A validated distribution extracts only its declared inert files"
        );
    }

    [Fact]
    public void Does_not_overwrite_an_extraction_directory()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        string extractedFixture = Path.Combine(directory, "extracted-release");
        using var original = ArchiveFixture();
        ReleaseArchive.Extract(original, extractedFixture);
        using var archive = ArchiveFixture();
        Assert.Throws<IOException>(() => ReleaseArchive.Extract(archive, extractedFixture));
    }

    [Fact]
    public void Fits_a_tray_menu_above_its_icon()
    {
        var work = new PreviewRect(0, 0, 1920, 1040);
        var icon = new PreviewRect(1830, 1050, 24, 24);
        var menu = TrayMenuLayout.Fit(work, icon, 1, 286, 390);
        Assert.True(
            menu.X >= 0 && menu.X + menu.Width <= 1920 && menu.Y + menu.Height < icon.Y,
            "Tray menu opens above its icon on the icon monitor"
        );
    }

    [Fact]
    public void Fits_a_tray_menu_at_negative_monitor_origins()
    {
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
    }

    [Fact]
    public void Fits_a_tray_menu_inside_small_work_areas()
    {
        var small = TrayMenuLayout.Fit(new(0, 0, 260, 190), new(250, 190, 24, 24), 2, 286, 500);
        Assert.True(
            small.Width <= 240 && small.Height <= 170 && small.X >= 10 && small.Y >= 10,
            "Tray menu stays inside small work areas instead of following the dock"
        );
    }

    [Fact]
    public void Clamps_the_tray_menu_at_the_left_edge()
    {
        var work = new PreviewRect(0, 0, 1920, 1040);
        var leftEdge = TrayMenuLayout.Fit(work, new(0, 1040, 20, 20), 1, 286, 390);
        Assert.True(leftEdge.X == 10, "Tray menu clamps at the left screen edge");
    }

    [Fact]
    public void Falls_back_when_tray_scale_is_invalid()
    {
        var work = new PreviewRect(0, 0, 1920, 1040);
        var icon = new PreviewRect(1830, 1050, 24, 24);
        var menu = TrayMenuLayout.Fit(work, icon, 1, 286, 390);
        var fallback = TrayMenuLayout.Fit(work, icon, double.NaN, 286, 390);
        Assert.True(
            fallback == menu,
            "Tray menu falls back to a valid scale for invalid DPI input"
        );
    }

    [Fact]
    public void Finds_a_stable_windows_x64_asset()
    {
        var available = GitHubUpdate.Parse(Metadata(Digest), new Version(1, 0, 0));
        Assert.True(
            available is { Version: "9.8.7", AssetId: 123 },
            "A stable release exposes exactly the matching Windows x64 asset"
        );
    }

    [Fact]
    public void Normalizes_the_installed_four_part_version()
    {
        Assert.True(
            GitHubUpdate.Parse(Metadata(Digest), new Version(9, 8, 7, 0)) == null,
            "Remote checking normalizes the installed four-part version"
        );
    }

    [Fact]
    public void Never_offers_a_downgrade()
    {
        Assert.True(
            GitHubUpdate.Parse(Metadata(Digest), new Version(10, 0, 0)) == null,
            "Remote checking never offers a downgrade"
        );
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Ignores_unpublished_versions(bool draft, bool prerelease)
    {
        Assert.Null(
            GitHubUpdate.Parse(
                Metadata(Digest, draft: draft, prerelease: prerelease),
                new Version(1, 0, 0)
            )
        );
    }

    [Theory]
    [InlineData("digest")]
    [InlineData("tag")]
    [InlineData("asset")]
    [InlineData("size")]
    [InlineData("{}")]
    [InlineData("[]")]
    public void Rejects_invalid_release_metadata(string kind)
    {
        string invalid = kind switch
        {
            "digest" => Metadata(""),
            "tag" => Metadata(Digest, tag: "v9.8.7-beta"),
            "asset" => Metadata(Digest, name: "Other.exe"),
            "size" => Metadata(Digest, size: 268435457),
            _ => kind,
        };
        Assert.Throws<InvalidDataException>(() =>
            GitHubUpdate.Parse(invalid, new Version(1, 0, 0))
        );
    }

    [Fact]
    public async Task Checks_the_fixed_public_repository_without_credentials()
    {
        using var http = new HttpClient(
            new QuotaTestHttpHandler(request =>
            {
                Assert.True(
                    request.RequestUri!.AbsoluteUri
                        == "https://api.github.com/repos/danieljcorreac/brisa-dock/releases/latest"
                        && request.Headers.Authorization == null,
                    "Public release checking uses only the fixed repository without credentials"
                );
                return new(HttpStatusCode.OK) { Content = new StringContent(Metadata(Digest)) };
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
    }

    [Fact]
    public async Task Does_not_request_CLI_authentication_for_missing_releases()
    {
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
                Failure.CodeOf(error) == FailureCode.UpdateNotPublished
                    && !FailureText.Describe(error).Contains("CLI", StringComparison.Ordinal),
                "An unavailable public release never asks for CLI authentication"
            );
        }
    }

    [Fact]
    public async Task Reports_public_API_rate_limits()
    {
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
                Failure.CodeOf(error) == FailureCode.UpdateRateLimited
                    && FailureText
                        .Describe(error)
                        .Contains("temporalmente", StringComparison.Ordinal),
                "Public API rate limits produce a retry-later message instead of an authentication flow"
            );
        }
    }

    [Fact]
    public async Task Limits_the_size_of_anonymous_release_metadata()
    {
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
    }

    [Fact]
    public async Task Rejects_a_remote_version_mismatch_and_cleans_temporary_files()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var available = GitHubUpdate.Parse(Metadata(Digest), new Version(1, 0, 0));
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
                return new(HttpStatusCode.OK) { Content = new ByteArrayContent(Package) };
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
    }

    [Fact]
    public async Task Extracts_a_verified_inert_update()
    {
        using var temp = new TemporaryDirectory();
        var directory = temp.Path;
        var available = GitHubUpdate.Parse(Metadata(Digest), new Version(1, 0, 0));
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
                return new(HttpStatusCode.OK) { Content = new ByteArrayContent(Package) };
            })
        );
        using var downloads = new GitHubUpdates(binaryHttp);
        using var versionStream = new MemoryStream(Package);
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
    }

    [Fact]
    public void Rejects_truncated_downloads()
    {
        var available = GitHubUpdate.Parse(Metadata(Digest), new Version(1, 0, 0));
        try
        {
            using var broken = new MemoryStream(Package[..^1]);
            available!.Verify(broken);
            Assert.Fail("Truncated download must fail");
        }
        catch (InvalidDataException)
        {
            Assert.True(true, "Remote checking rejects truncated downloads before extraction");
        }
    }

    [Fact]
    public void Rejects_a_mismatched_download_digest()
    {
        var available = GitHubUpdate.Parse(Metadata(Digest), new Version(1, 0, 0));
        try
        {
            using var altered = new MemoryStream(Package);
            (available! with { Sha256 = new string('0', 64) }).Verify(altered);
            Assert.Fail("Changed digest must fail");
        }
        catch (InvalidDataException)
        {
            Assert.True(true, "Remote checking rejects a mismatched GitHub SHA-256 digest");
        }
    }
}
