using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ApplicationsTests
{
    [Fact]
    public void Groups_hosted_applications()
    {
        var hosted = RunningApps.Group([
            new(10, "App A", "a.exe", "A", "ApplicationFrameHost.exe"),
            new(11, "App B", "b.exe", "B", "ApplicationFrameHost.exe"),
        ]);
        Assert.True(
            hosted.Count == 2
                && hosted.All(a => a.Windows[0].HostExecutable == "ApplicationFrameHost.exe"),
            "Store applications hosted by one process keep distinct identities and validation hosts"
        );
    }

    [Fact]
    public void Normalizes_and_reorders_application_groups()
    {
        var groupedApps = RunningApps.Group([
            new(2, "Second", @"C:\Apps\Tool.exe", "Tool"),
            new(1, "First", "c:/apps/tool.exe", "Tool"),
            new(1, "Duplicate", @"C:\Apps\Tool.exe", "Tool"),
            new(0, "Invalid", "x.exe", "x"),
            new(3, "", "x.exe", "x"),
        ]);
        Assert.True(
            groupedApps.Count == 1
                && groupedApps[0].Windows.Select(w => w.Handle).SequenceEqual(new long[] { 1, 2 }),
            "Running windows grouped by executable with stable ordering and duplicate filtering"
        );
        var groupedSettings = new DockSettings
        {
            Apps = [new("a", "App A", "a.exe"), new("b", "App B", "b.exe")],
            AppGroups =
            [
                new("work", " Work ", ["a", "missing", "a"], "wrong"),
                new("play", "Play", ["a", "b"]),
                new("work", "Duplicate", ["b"]),
            ],
        };
        groupedSettings.Normalize();
        Assert.True(
            groupedSettings.AppGroups.Count == 2
                && groupedSettings.AppGroups[0].Name == "Work"
                && groupedSettings.AppGroups[0].Accent == "mint"
                && groupedSettings.AppGroups[0].AppIds.SequenceEqual(new[] { "a" })
                && groupedSettings.AppGroups[1].AppIds.SequenceEqual(new[] { "b" }),
            "Groups normalize duplicate identities, missing shortcuts and exclusive membership"
        );
        Assert.True(
            !AppGroups.Assign(groupedSettings, "a", "missing")
                && groupedSettings.AppGroups[0].AppIds.Contains("a"),
            "Invalid group assignment preserves existing membership"
        );
        Assert.True(
            AppGroups.Assign(groupedSettings, "a", "play")
                && groupedSettings.AppGroups[0].AppIds.Count == 0
                && groupedSettings.AppGroups[1].AppIds.SequenceEqual(new[] { "b", "a" }),
            "Moving a shortcut transfers membership without losing pinned app"
        );
        var roundtripGroups = JsonSerializer.Deserialize<DockSettings>(
            JsonSerializer.Serialize(groupedSettings)
        )!;
        roundtripGroups.Normalize();
        Assert.True(
            roundtripGroups.AppGroups[1].AppIds.SequenceEqual(new[] { "b", "a" })
                && roundtripGroups.Apps.Count == 2,
            "Group names, order and members survive settings roundtrip"
        );
        AppGroups.RemoveShortcut(groupedSettings, "a");
        Assert.True(
            groupedSettings.Apps.Count == 1
                && groupedSettings.AppGroups.All(g => !g.AppIds.Contains("a")),
            "Unpinning removes group references without affecting other shortcuts"
        );
        roundtripGroups.AppGroups.Clear();
        Assert.True(
            roundtripGroups.Apps.Count == 2,
            "Dissolving groups preserves all pinned shortcuts"
        );
        Assert.True(
            AppGroups.Normalize([new("empty", "", null!, null!)], []).Single()
                is { Name: "Grupo", Accent: "mint", AppIds.Count: 0 },
            "Malformed empty group data receives safe defaults"
        );
        Assert.True(
            WindowPreviewLayout.Fit(1920, 1080, new(10, 10, 300, 150), new(0, 0, 800, 600))
                == new PreviewRect(26, 10, 267, 150),
            "Window preview preserves aspect ratio and centers inside slot"
        );
        Assert.True(
            WindowPreviewLayout.Fit(100, 200, new(0, 0, 300, 150), new(0, 0, 800, 600))
                == new PreviewRect(112, 0, 75, 150),
            "Portrait window preview fits without distortion"
        );
        Assert.True(
            WindowPreviewLayout.Fit(1920, 1080, new(10, -40, 300, 150), new(0, 0, 800, 600)) == null
                && WindowPreviewLayout.Fit(0, 1080, new(0, 0, 100, 100), new(0, 0, 800, 600))
                    == null,
            "Native previews stay hidden outside viewport or for invalid source size"
        );
        Assert.True(
            StartupCommand.Build(@"C:\My Apps\BrisaDock.exe") == "\"C:\\My Apps\\BrisaDock.exe\"",
            "Startup executable path is quoted without shell expansion"
        );
        try
        {
            StartupCommand.Build("C:\\Bad\"name.exe");
            Assert.Fail("Invalid startup path must fail");
        }
        catch (ArgumentException)
        {
            Assert.True(true, "Startup rejects embedded quotes");
        }
        try
        {
            StartupCommand.Build("C:\\" + new string('a', 260) + ".exe");
            Assert.Fail("Overlong startup path must fail");
        }
        catch (ArgumentException)
        {
            Assert.True(true, "Startup rejects command beyond Windows Run limit");
        }
    }

    [Fact]
    public void Matches_shell_shortcuts_and_running_applications()
    {
        Assert.True(
            AppTargets.AppId(@"shell:AppsFolder\Vendor.App_123!Main") == "Vendor.App_123!Main",
            "Packaged application target preserves AUMID"
        );
        Assert.True(
            AppTargets.AppId(@"shell:AppsFolder\..\bad") == null
                && AppTargets.AppId("shell:AppsFolder\\") == null,
            "Application target rejects malformed identity"
        );
        Assert.True(
            AppTargets.Identity("steam://run/620") == AppTargets.Identity("steam://rungameid/620"),
            "Steam shortcut aliases share game identity"
        );
        Assert.True(
            new[]
            {
                "steam://user@run/620",
                "steam://run:12/620",
                "steam://run/+620",
                "steam://run/0",
                "steam://run/620?x=1",
                "steam://run/620/1",
                "https://run/620",
            }.All(t => AppTargets.SteamId(t) == null),
            "Steam game identity rejects invalid IDs and additional commands"
        );
        var packagedApps = RunningApps.Group(
            new[]
            {
                new AppWindowInfo(901, "One", "host.exe", "One", AppUserModelId: "Package!One"),
                new AppWindowInfo(902, "Two", "host.exe", "Two", AppUserModelId: "Package!Two"),
            }
        );
        Assert.True(
            packagedApps.Count == 2
                && packagedApps.All(a => RunningApps.Matches(a.LaunchTarget, a)),
            "Distinct packaged identities do not merge under one host"
        );
        var steamApps = RunningApps.Group(
            new[]
            {
                new AppWindowInfo(
                    903,
                    "Game",
                    @"C:\Games\Game.exe",
                    "Game",
                    LaunchTarget: "steam://rungameid/620"
                ),
                new AppWindowInfo(
                    904,
                    "Steam",
                    @"C:\Steam\steamwebhelper.exe",
                    "Steam",
                    LaunchTarget: "steam://open/main"
                ),
                new AppWindowInfo(
                    905,
                    "Steam",
                    @"C:\Steam\steam.exe",
                    "Steam",
                    LaunchTarget: "steam://open/main"
                ),
            }
        );
        Assert.True(
            steamApps.Count == 2
                && RunningApps.Matches("steam://run/620", steamApps.First(a => a.Name == "Game")),
            "Steam helpers group together without merging games"
        );
        Assert.True(
            !RunningApps.Matches(@"shell:AppsFolder\Package!Three", packagedApps[0]),
            "Unrelated packaged app does not match"
        );
        var steamMeta = SteamGameMetadata.Parse(
            "\"AppState\" { \"appid\" \"620\" \"name\" \"Portal 2\" \"installdir\" \"Portal 2\" }"
        );
        Assert.True(
            steamMeta is { Id: "620", Name: "Portal 2", InstallFolder: "Portal 2" },
            "Steam installed game manifest"
        );
        Assert.True(
            SteamGameMetadata.Parse("AppState { appid 620 name Game installdir ../escape }")
                == null,
            "Steam manifest cannot escape install directory"
        );
        Assert.True(
            ValveKeyValues
                .Parse("// ignored\n root { key \"quoted \\\"value\\\"\" }")[0]
                .Children[0]
                .Value == "quoted \"value\"",
            "Valve metadata comments and escaped quotes"
        );
        bool rejectedVdf = false;
        try
        {
            ValveKeyValues.Parse("root { key value");
        }
        catch (FormatException)
        {
            rejectedVdf = true;
        }
        Assert.True(rejectedVdf, "Truncated Valve metadata rejected");
        if (OperatingSystem.IsWindows())
            Assert.True(
                SteamGameMetadata
                    .Libraries("libraryfolders { 0 { path \"C:\\\\Steam\" } 1 \"D:\\\\Steam\" }")
                    .Count == 2,
                "Modern and legacy Steam library paths"
            );

        var dockerFrontend = @"C:\Program Files\Docker\Docker\frontend\Docker Desktop.exe";
        var dockerLauncher = @"C:\Program Files\Docker\Docker\Docker Desktop.exe";
        Assert.True(
            AppLauncherPaths.DockerLauncher(dockerFrontend) == dockerLauncher,
            "Docker frontend layout resolves to launcher candidate"
        );
        Assert.True(
            AppLauncherPaths.DockerLauncher(@"D:/Apps/Docker/frontend/Docker Desktop.exe")
                == @"D:\Apps\Docker\Docker Desktop.exe",
            "Docker layout allows another installation drive"
        );
        Assert.True(
            AppLauncherPaths.DockerLauncher(@"C:\Other\frontend\Docker Desktop.exe") == null
                && AppLauncherPaths.DockerLauncher(@"C:\Docker\frontend\Other.exe") == null,
            "Unrelated frontends are not Docker launchers"
        );
        var dockerRunning = RunningApps.Group(
            new[]
            {
                new AppWindowInfo(
                    1001,
                    "Containers",
                    dockerFrontend,
                    "Docker",
                    LaunchTarget: dockerLauncher
                ),
            }
        );
        Assert.True(
            RunningApps.Matches(dockerLauncher, dockerRunning[0])
                && RunningApps.Matches(dockerFrontend, dockerRunning[0]),
            "Docker pinned launcher matches real frontend without changing its executable"
        );
        Assert.True(
            !RunningApps.Matches(@"D:\Other\Docker Desktop.exe", dockerRunning[0]),
            "Same filename in another directory is not a launcher match"
        );
        var browserProfiles = RunningApps.Group(
            new[]
            {
                new AppWindowInfo(
                    1002,
                    "Default",
                    @"C:\Chrome\chrome.exe",
                    "Chrome",
                    AppUserModelId: "Chrome"
                ),
                new AppWindowInfo(
                    1003,
                    "Work",
                    @"C:\Chrome\chrome.exe",
                    "Chrome",
                    AppUserModelId: "Chrome.Work"
                ),
            }
        );
        var genericBrowser = RunningApps.ForTarget(@"C:\Chrome\chrome.exe", browserProfiles);
        Assert.True(
            genericBrowser?.Windows.Count == 2,
            "Generic browser shortcut includes all matching profiles"
        );
        Assert.True(
            RunningApps
                .ForTarget(@"shell:AppsFolder\Chrome.Work", browserProfiles)
                ?.Windows.Single()
                .Handle == 1003,
            "Specific browser shortcut preserves its own profile"
        );
        Assert.True(
            RunningApps.ForTarget(@"C:\Missing\chrome.exe", browserProfiles) == null,
            "Unrelated browser path remains unmatched"
        );
        Assert.True(
            RunningApps.ForTarget(dockerLauncher, dockerRunning)?.Windows[0].Executable
                == dockerFrontend,
            "Launcher grouping preserves executable for HWND validation"
        );
        Assert.True(
            WindowPreviewLayout.Fit(1920, 1080, new(20, 30, 300, 142), new(0, 80, 410, 400))
                == null,
            "Scrolled native preview cannot overlap panel header"
        );
        Assert.True(
            WindowPreviewLayout.Fit(1920, 1080, new(20, 420, 300, 142), new(0, 80, 410, 400))
                == null,
            "Scrolled native preview cannot overlap panel footer"
        );

        Assert.True(
            AppLauncherPaths.UpdaterApplication(
                @"C:\Apps\Tool\Update.exe",
                "--processStart Tool.exe"
            ) == "Tool.exe",
            "Updater shortcut selects its application rather than Update.exe"
        );
        Assert.True(
            AppLauncherPaths.UpdaterApplication(
                @"C:\Apps\Tool\Update.exe",
                "--processStart \"My Tool.exe\""
            ) == "My Tool.exe",
            "Updater supports quoted application names"
        );
        Assert.True(
            AppLauncherPaths.UpdaterApplication(
                @"C:\Apps\Tool\Update.exe",
                "--processStart=Tool.exe"
            ) == "Tool.exe",
            "Updater accepts equals argument form"
        );
        Assert.True(
            new[]
            {
                "--processStart Tool.exe --process-start-args profile",
                "--uninstall",
                "--processStart ..\\Other.exe",
                "--processStart C:\\Other.exe",
                "--processStart \"Tool.exe\" --other",
                "--processStart .exe",
            }.All(a => AppLauncherPaths.UpdaterApplication(@"C:\Apps\Tool\Update.exe", a) == null),
            "Updater identity rejects other commands, profiles and external paths"
        );
        Assert.True(
            AppLauncherPaths.UpdaterApplication(
                @"C:\Apps\Tool\Other.exe",
                "--processStart Tool.exe"
            ) == null,
            "Unrelated launchers are not treated as updaters"
        );
        Assert.True(
            AppLauncherPaths.UpdaterRoot(@"C:\Apps\Tool\app-1.2.3-beta.1\Tool.exe")
                == @"C:\Apps\Tool"
                && AppLauncherPaths.UpdaterRoot(@"C:\Apps\Tool\current\Tool.exe")
                    == @"C:\Apps\Tool",
            "Updater identity supports version folders and current links"
        );
        Assert.True(
            AppLauncherPaths.UpdaterRoot(@"C:\Apps\Tool\app-work\Tool.exe") == null,
            "Arbitrary app folders cannot become updater identities"
        );
        var updaterIdentity = AppLauncherPaths.UpdaterIdentity(@"C:\Apps\Tool", "Tool.exe");
        var updatingApp = RunningApps.Group(
            new[]
            {
                new AppWindowInfo(
                    1101,
                    "Old",
                    @"C:\Apps\Tool\app-1.0.0\Tool.exe",
                    "Tool",
                    ApplicationIdentity: updaterIdentity
                ),
                new AppWindowInfo(
                    1102,
                    "New",
                    @"C:\Apps\Tool\app-2.0.0\Tool.exe",
                    "Tool",
                    ApplicationIdentity: updaterIdentity
                ),
            }
        );
        Assert.True(
            updatingApp.Count == 1
                && RunningApps.ForTarget(updaterIdentity, updatingApp)?.Windows.Count == 2,
            "Updating an application keeps both versions under its original shortcut"
        );
        Assert.True(
            !RunningApps.Matches(
                AppLauncherPaths.UpdaterIdentity(@"D:\Another\Tool", "Tool.exe"),
                updatingApp[0]
            ),
            "Same updater application name in another installation remains separate"
        );
        Assert.True(
            updatingApp[0].Windows[0].Executable.EndsWith(@"app-1.0.0\Tool.exe"),
            "Updater matching preserves the real process executable for window validation"
        );

        Assert.True(
            !DockReservation.Enabled(false, false)
                && !DockReservation.Enabled(true, true)
                && DockReservation.Enabled(true, false),
            "Reservation is opt-in and releases its space for auto-hide"
        );
        Assert.True(
            DockReservation.Thickness(90, 12, 1080) == 114
                && DockReservation.Thickness(200, 50, 550) == 183,
            "Reserved strip includes both gaps and stays bounded on a short monitor"
        );
        Assert.True(
            DockReservation.IncludeOwnSpace(new(0, 114, 1920, 926), new(0, 0, 1920, 114), true)
                == new PreviewRect(0, 0, 1920, 1040),
            "Top reservation does not progressively shrink the dock work area"
        );
        Assert.True(
            DockReservation.IncludeOwnSpace(
                new(-1920, 0, 1920, 900),
                new(-1920, 900, 1920, 100),
                false
            ) == new PreviewRect(-1920, 0, 1920, 1000),
            "Bottom reservation handles monitors with negative origins"
        );
        Assert.True(
            DockReservation.IncludeOwnSpace(new(0, 0, 1920, 1080), new(1920, 0, 1920, 100), true)
                == new PreviewRect(0, 0, 1920, 1080),
            "Reservation cannot expand a different monitor work area"
        );

        Assert.True(
            AccessibilityPolicy.Resolve(false, true, false, false, true).ReducedMotion,
            "Windows disabled animations apply without changing the user preference"
        );
        Assert.True(
            !AccessibilityPolicy.Resolve(false, false, false, true, true).ReducedMotion
                && !AccessibilityPolicy.Resolve(false, false, true, true, true).HighContrast,
            "Following Windows accessibility can be disabled explicitly"
        );
        Assert.True(
            AccessibilityPolicy.Resolve(true, false, true, false, false).ReducedMotion,
            "Explicit reduced motion always applies"
        );
        Assert.True(
            AccessibilityPolicy.Resolve(false, true, true, true, true)
                is { HighContrast: true, Translucent: false },
            "High contrast uses an opaque readable surface"
        );
        Assert.True(
            AccessibilityPolicy.Resolve(false, true, true, false, true)
                is { HighContrast: false, ReducedMotion: false, Translucent: true },
            "Ending Windows contrast returns the requested material"
        );
    }
}
