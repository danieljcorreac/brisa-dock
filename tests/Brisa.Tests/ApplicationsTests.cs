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
    public void Groups_running_windows_by_executable_and_filters_duplicates()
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
    }

    static DockSettings GroupFixture()
    {
        var settings = new DockSettings
        {
            Apps = [new("a", "App A", "a.exe"), new("b", "App B", "b.exe")],
            AppGroups =
            [
                new("work", " Work ", ["a", "missing", "a"], "wrong"),
                new("play", "Play", ["a", "b"]),
                new("work", "Duplicate", ["b"]),
            ],
        };
        settings.Normalize();
        return settings;
    }

    [Fact]
    public void Normalizes_group_names_accents_and_exclusive_membership()
    {
        var groupedSettings = GroupFixture();
        Assert.True(
            groupedSettings.AppGroups.Count == 2
                && groupedSettings.AppGroups[0].Name == "Work"
                && groupedSettings.AppGroups[0].Accent == "mint"
                && groupedSettings.AppGroups[0].AppIds.SequenceEqual(new[] { "a" })
                && groupedSettings.AppGroups[1].AppIds.SequenceEqual(new[] { "b" }),
            "Groups normalize duplicate identities, missing shortcuts and exclusive membership"
        );
    }

    [Fact]
    public void An_unknown_group_preserves_membership()
    {
        var groupedSettings = GroupFixture();
        Assert.True(
            !AppGroups.Assign(groupedSettings, "a", "missing")
                && groupedSettings.AppGroups[0].AppIds.Contains("a"),
            "Invalid group assignment preserves existing membership"
        );
    }

    [Fact]
    public void Moving_a_shortcut_transfers_group_membership()
    {
        var groupedSettings = GroupFixture();
        Assert.True(
            AppGroups.Assign(groupedSettings, "a", "play")
                && groupedSettings.AppGroups[0].AppIds.Count == 0
                && groupedSettings.AppGroups[1].AppIds.SequenceEqual(new[] { "b", "a" }),
            "Moving a shortcut transfers membership without losing pinned app"
        );
    }

    [Fact]
    public void Group_membership_survives_settings_roundtrip()
    {
        var groupedSettings = GroupFixture();
        AppGroups.Assign(groupedSettings, "a", "play");
        var roundtripGroups = JsonSerializer.Deserialize<DockSettings>(
            JsonSerializer.Serialize(groupedSettings)
        )!;
        roundtripGroups.Normalize();
        Assert.True(
            roundtripGroups.AppGroups[1].AppIds.SequenceEqual(new[] { "b", "a" })
                && roundtripGroups.Apps.Count == 2,
            "Group names, order and members survive settings roundtrip"
        );
    }

    [Fact]
    public void Unpinning_a_shortcut_removes_its_group_references()
    {
        var groupedSettings = GroupFixture();
        AppGroups.Assign(groupedSettings, "a", "play");
        AppGroups.RemoveShortcut(groupedSettings, "a");
        Assert.True(
            groupedSettings.Apps.Count == 1
                && groupedSettings.AppGroups.All(g => !g.AppIds.Contains("a")),
            "Unpinning removes group references without affecting other shortcuts"
        );
    }

    [Fact]
    public void Clearing_groups_preserves_pinned_shortcuts()
    {
        var groupedSettings = GroupFixture();
        AppGroups.Assign(groupedSettings, "a", "play");
        var roundtrip = JsonSerializer.Deserialize<DockSettings>(
            JsonSerializer.Serialize(groupedSettings)
        )!;
        roundtrip.Normalize();
        roundtrip.AppGroups.Clear();
        Assert.Equal(2, roundtrip.Apps.Count);
    }

    [Fact]
    public void Empty_group_data_gets_safe_defaults()
    {
        Assert.True(
            AppGroups.Normalize([new("empty", "", null!, null!)], []).Single()
                is { Name: "Grupo", Accent: "mint", AppIds.Count: 0 },
            "Malformed empty group data receives safe defaults"
        );
    }

    [Theory]
    [InlineData(1920, 1080, 10, 26, 10, 267, 150)]
    [InlineData(100, 200, 0, 112, 0, 75, 150)]
    public void Fits_window_previews_without_distortion(
        int width,
        int height,
        int slotOrigin,
        int left,
        int top,
        int expectedWidth,
        int expectedHeight
    )
    {
        Assert.Equal(
            new PreviewRect(left, top, expectedWidth, expectedHeight),
            WindowPreviewLayout.Fit(
                width,
                height,
                new(slotOrigin, slotOrigin, 300, 150),
                new(0, 0, 800, 600)
            )
        );
    }

    [Theory]
    [InlineData(1920, 10, -40, 300, 150)]
    [InlineData(0, 0, 0, 100, 100)]
    public void Hides_previews_outside_the_viewport_or_with_an_invalid_source(
        int width,
        int left,
        int top,
        int slotWidth,
        int slotHeight
    ) =>
        Assert.Null(
            WindowPreviewLayout.Fit(
                width,
                1080,
                new(left, top, slotWidth, slotHeight),
                new(0, 0, 800, 600)
            )
        );

    [Fact]
    public void Quotes_the_startup_executable_without_shell_expansion()
    {
        Assert.True(
            StartupCommand.Build(@"C:\My Apps\BrisaDock.exe") == "\"C:\\My Apps\\BrisaDock.exe\"",
            "Startup executable path is quoted without shell expansion"
        );
    }

    [Fact]
    public void Startup_rejects_embedded_quotes() =>
        Assert.Throws<ArgumentException>(() => StartupCommand.Build("C:\\Bad\"name.exe"));

    [Fact]
    public void Startup_rejects_a_command_beyond_the_Windows_Run_limit() =>
        Assert.Throws<ArgumentException>(() =>
            StartupCommand.Build("C:\\" + new string('a', 260) + ".exe")
        );

    [Fact]
    public void Parses_packaged_shortcut_identity()
    {
        Assert.True(
            AppTargets.AppId(@"shell:AppsFolder\Vendor.App_123!Main") == "Vendor.App_123!Main",
            "Packaged application target preserves AUMID"
        );
    }

    [Theory]
    [InlineData(@"shell:AppsFolder\..\bad")]
    [InlineData("shell:AppsFolder\\")]
    public void Rejects_malformed_packaged_shortcuts(string target) =>
        Assert.Null(AppTargets.AppId(target));

    [Fact]
    public void Steam_shortcut_aliases_share_game_identity() =>
        Assert.True(
            AppTargets.Identity("steam://run/620") == AppTargets.Identity("steam://rungameid/620"),
            "Steam shortcut aliases share game identity"
        );

    [Theory]
    [InlineData("steam://user@run/620")]
    [InlineData("steam://run:12/620")]
    [InlineData("steam://run/+620")]
    [InlineData("steam://run/0")]
    [InlineData("steam://run/620?x=1")]
    [InlineData("steam://run/620/1")]
    [InlineData("https://run/620")]
    public void Rejects_invalid_steam_targets(string target) =>
        Assert.Null(AppTargets.SteamId(target));

    [Fact]
    public void Distinct_packaged_apps_do_not_merge_under_one_host()
    {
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
        Assert.True(
            !RunningApps.Matches(@"shell:AppsFolder\Package!Three", packagedApps[0]),
            "Unrelated packaged app does not match"
        );
    }

    [Fact]
    public void Steam_helpers_group_without_merging_games()
    {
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
    }

    [Fact]
    public void Parses_and_validates_steam_game_manifests()
    {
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
    }

    [Fact]
    public void Parses_valve_metadata_comments_and_escapes()
    {
        Assert.True(
            ValveKeyValues
                .Parse("// ignored\n root { key \"quoted \\\"value\\\"\" }")[0]
                .Children[0]
                .Value == "quoted \"value\"",
            "Valve metadata comments and escaped quotes"
        );
    }

    [Fact]
    public void Rejects_truncated_valve_metadata() =>
        Assert.Throws<FormatException>(() => ValveKeyValues.Parse("root { key value"));

    [Fact]
    public void Reads_modern_and_legacy_steam_library_paths()
    {
        if (OperatingSystem.IsWindows())
            Assert.True(
                SteamGameMetadata
                    .Libraries("libraryfolders { 0 { path \"C:\\\\Steam\" } 1 \"D:\\\\Steam\" }")
                    .Count == 2,
                "Modern and legacy Steam library paths"
            );
    }

    [Fact]
    public void Docker_frontend_resolves_to_launcher_without_losing_process_identity()
    {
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
        Assert.True(
            RunningApps.ForTarget(dockerLauncher, dockerRunning)?.Windows[0].Executable
                == dockerFrontend,
            "Launcher grouping preserves executable for HWND validation"
        );
    }

    [Fact]
    public void Generic_browser_targets_include_profiles_but_specific_targets_do_not()
    {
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
    }

    [Theory]
    [InlineData(30)]
    [InlineData(420)]
    public void Scrolled_native_previews_stay_outside_panel_chrome(int top) =>
        Assert.Null(
            WindowPreviewLayout.Fit(1920, 1080, new(20, top, 300, 142), new(0, 80, 410, 400))
        );

    [Fact]
    public void Updater_shortcuts_accept_only_supported_application_arguments()
    {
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
    }

    [Fact]
    public void Updater_versions_preserve_original_shortcut_and_real_executable()
    {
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
    }

    [Fact]
    public void Reservation_preserves_work_area_and_accounts_for_dock_gaps()
    {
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
    }

    [Fact]
    public void Accessibility_policy_resolves_windows_and_explicit_preferences()
    {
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
