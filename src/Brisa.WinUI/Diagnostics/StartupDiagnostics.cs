using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal sealed partial class StartupDiagnostics(Action exit)
{
    async Task RunProbeAsync(Func<Task> probe)
    {
        try
        {
            await probe();
        }
        catch (Exception error) when (UiFailureBudget.IsRecoverable(error))
        {
            BackgroundDiagnostics.Record("startup-probe", error);
            exit();
        }
    }

    async Task CheckWindowEventsAsync()
    {
        var observed = new HashSet<uint>();
        var anchor = new Window();
        var probe = new Window { Title = "Brisa window event fixture" };
        nint hwnd = WinRT.Interop.WindowNative.GetWindowHandle(probe);
        using var changes = new WindowChanges(
            (kind, target) =>
            {
                if (target == hwnd)
                    observed.Add(kind);
            },
            (uint)Environment.ProcessId
        );
        probe.AppWindow.Show(false);
        await Task.Delay(250);
        probe.Activate();
        await Task.Delay(250);
        probe.Title = "Brisa window event fixture updated";
        await Task.Delay(250);
        bool titleMatches = WindowNativeMethods.ReadWindowTitle(hwnd) == probe.Title;
        bool classFound = WindowNativeMethods.ReadWindowClass(hwnd).Length != 0;
        var process = SystemStatsNativeMethods.OpenProcess(
            0x1000,
            false,
            (uint)Environment.ProcessId
        );
        bool pathMatches = false;
        if (process != 0)
        {
            try
            {
                pathMatches = string.Equals(
                    SystemStatsNativeMethods.ReadProcessPath(process),
                    Environment.ProcessPath,
                    StringComparison.OrdinalIgnoreCase
                );
            }
            finally
            {
                SystemStatsNativeMethods.CloseHandle(process);
            }
        }
        probe.AppWindow.Hide();
        await Task.Delay(250);
        probe.Close();
        await Task.Delay(250);
        DiagnosticFiles.Append(
            "brisa-window-event-check.jsonl",
            System.Text.Json.JsonSerializer.Serialize(
                new
                {
                    Registered = changes.Active,
                    Events = observed.Order().ToArray(),
                    ForegroundObserved = observed.Contains(3),
                    TitleMatches = titleMatches,
                    ClassFound = classFound,
                    ProcessPathMatches = pathMatches,
                    Passed = changes.Active
                        && titleMatches
                        && classFound
                        && pathMatches
                        && observed.Contains(3)
                        && observed.Contains(0x8001)
                        && observed.Contains(0x8002)
                        && observed.Contains(0x8003)
                        && observed.Contains(0x800C),
                }
            ) + Environment.NewLine
        );
        anchor.Close();
        exit();
    }

    public bool TryDispatch(LaunchOptions options)
    {
        if (options.ReviewFixtures && options.Has("--check-widget-scale"))
        {
            CheckWidgetScale();
            return true;
        }
        if (options.ReviewFixtures && options.Has("--check-window-events"))
        {
            _ = RunProbeAsync(CheckWindowEventsAsync);
            return true;
        }
        string? packageCheck = options.CheckPackage;
        if (packageCheck != null)
        {
            object report;
            try
            {
                var package = MainWindow.VerifyLocalPackage(packageCheck);
                report = new
                {
                    Passed = true,
                    package.Version,
                    Count = package.Files.Count,
                };
            }
            catch (Exception e)
            {
                // Deliberate catch-all: any failure becomes the check report.
                report = new { Passed = false, Error = e.Message };
            }
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "brisa-package-check.json"),
                System.Text.Json.JsonSerializer.Serialize(report)
            );
            exit();
            return true;
        }
        if (options.CheckTrayPlacement || options.ReviewTrayMenu)
        {
            _ = RunProbeAsync(() => CheckTrayPlacementAsync(options.ReviewTrayMenu));
            return true;
        }
        if (options.CheckReservation)
        {
            _ = RunProbeAsync(CheckReservationAsync);
            return true;
        }
        if (options.CheckLaunchers)
        {
            object report;
            try
            {
                report = ShellWorker.Run(LauncherChecks.Run).GetAwaiter().GetResult();
            }
            catch (Exception e)
            {
                // Deliberate catch-all: any failure becomes the check report.
                report = new { Passed = false, Error = e.ToString() };
            }
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "brisa-launchers-check.json"),
                System.Text.Json.JsonSerializer.Serialize(report, SharedJsonOptions.Indented)
            );
            exit();
            return true;
        }
        if (options.CheckApps)
        {
            try
            {
                var apps = InstalledApplications.Read(true).GetAwaiter().GetResult();
                var sample = apps.Where(a => a.Source == "Steam")
                    .Take(2)
                    .Concat(
                        apps.Where(a =>
                            a.Name.Contains("ChatGPT")
                            || a.Name.Contains("Docker")
                            || a.Name.Contains("Fork")
                            || a.Name.Contains("Codex")
                            || a.Name.Contains("Claude")
                            || a.Name.Contains("Calcul")
                            || a.Name.Contains("Chrome")
                        )
                    )
                    .DistinctBy(a => a.Target)
                    .ToArray();
                var report = new
                {
                    Count = apps.Count,
                    Sources = apps.GroupBy(a => a.Source)
                        .Select(g => new { Source = g.Key, Count = g.Count() }),
                    Samples = sample.Select(a => new
                    {
                        a.Name,
                        a.Source,
                        Identity = Brisa.Core.AppTargets.Identity(
                            ShortcutIdentity.Resolve(a.Target)
                        ),
                        HasArguments = ShortcutIdentity.Describe(a.Target).Arguments.Length > 0,
                        Icon = ShellIcons.Read(a.Target).GetAwaiter().GetResult() is { Width: > 0 },
                    }),
                    Windows = DesktopWindows
                        .Read()
                        .Select(a => new
                        {
                            a.Name,
                            AppId = a.Windows[0].AppUserModelId,
                            Target = a.LaunchTarget,
                            Matched = apps.Any(i =>
                                Brisa.Core.RunningApps.Matches(
                                    ShortcutIdentity.Resolve(i.Target),
                                    a
                                )
                            ),
                        }),
                };
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-apps-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(report, SharedJsonOptions.Indented)
                );
            }
            catch (Exception e)
            {
                // Deliberate catch-all: any failure becomes the check report.
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-apps-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(new { Error = e.ToString() })
                );
            }
            exit();
            return true;
        }
        if (options.CheckRecovery)
        {
            CheckRecovery();
            return true;
        }
        if (options.CheckNotification)
        {
            _ = RunProbeAsync(CheckNotificationAsync);
            return true;
        }
        if (options.CheckRecents)
        {
            try
            {
                var report = Task.Run(() =>
                        DesktopWindows
                            .Read()
                            .Select(app =>
                            {
                                var documents = RecentDocuments.Read(
                                    (nint)app.Windows[0].Handle,
                                    null
                                );
                                return new
                                {
                                    app.Name,
                                    documents.Identified,
                                    Count = documents.Items.Count,
                                };
                            })
                            .ToArray()
                    )
                    .GetAwaiter()
                    .GetResult();
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-recents-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(report)
                );
            }
            catch (Exception e)
            {
                // Deliberate catch-all: any failure becomes the check report.
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-recents-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(new { Error = e.ToString() })
                );
            }
            exit();
            return true;
        }
        if (options.CheckAudio)
        {
            try
            {
                var outputs = Audio.Outputs();
                var checks = outputs
                    .Select(output =>
                    {
                        var before = Audio.Read(output.Id);
                        var sessions = Audio.ReadSessions(output.Id);
                        return new
                        {
                            output.Name,
                            output.Default,
                            Volume = before.Volume,
                            Sessions = sessions.Select(s => new
                            {
                                s.Name,
                                s.Volume,
                                s.Muted,
                                s.Active,
                            }),
                        };
                    })
                    .ToArray();
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-audio-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(checks)
                );
            }
            catch (Exception e)
            {
                // Deliberate catch-all: any failure becomes the check report.
                File.WriteAllText(
                    Path.Combine(AppContext.BaseDirectory, "brisa-audio-check.json"),
                    System.Text.Json.JsonSerializer.Serialize(new { Error = e.ToString() })
                );
            }
            exit();
            return true;
        }
        return false;
    }

    void CheckRecovery()
    {
        Window? probe = null;
        WindowsIntegration? integration = null;
        try
        {
            int checkpoints = 0,
                resumes = 0,
                layouts = 0,
                accessibility = 0,
                reveals = 0,
                menus = 0;
            probe = new Window { Title = "Brisa · Diagnóstico de recuperación" };
            probe.AppWindow.Hide();
            integration = new(
                WinRT.Interop.WindowNative.GetWindowHandle(probe),
                TimeProvider.System,
                () => reveals++,
                () => { },
                () => { },
                () => { },
                () => layouts++,
                () => resumes++,
                () => { },
                () => { },
                () => checkpoints++,
                () => accessibility++
            );
            var powerStates = new List<bool>();
            var lockStates = new List<bool>();
            integration.PowerSuspensionChanged += powerStates.Add;
            integration.SessionLockChanged += lockStates.Add;
            integration.QuickMenuRequested += _ => menus++;
            integration.ProbeLifecycleForChecks();
            bool trayRestored = integration.ProbeTrayRecoveryForChecks();
            integration.ProbeDisplayChangesForChecks();
            bool trayKeyboard = integration.ProbeTrayKeyboardForChecks();
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "brisa-recovery-check.json"),
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        Checkpoints = checkpoints,
                        Resumes = resumes,
                        TrayRestored = trayRestored,
                        TrayKeyboard = trayKeyboard,
                        Reveals = reveals,
                        Menus = menus,
                        Layouts = layouts,
                        AccessibilityRefreshes = accessibility,
                        PowerStates = powerStates,
                        LockStates = lockStates,
                        Passed = checkpoints == 2
                            && resumes == 2
                            && trayRestored
                            && trayKeyboard
                            && reveals == 1
                            && menus == 1
                            && layouts == 2
                            && powerStates.SequenceEqual([true, false, false])
                            && lockStates.SequenceEqual([true, false])
                            && accessibility == 1,
                        IsolatedWindow = true,
                    }
                )
            );
        }
        catch (Exception e)
        {
            // Deliberate catch-all: any failure becomes the check report.
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "brisa-recovery-check.json"),
                System.Text.Json.JsonSerializer.Serialize(new { Error = e.Message })
            );
        }
        finally
        {
            integration?.Dispose();
            probe?.Close();
            exit();
        }
    }

    async Task CheckNotificationAsync()
    {
        Window? probe = null;
        WindowsIntegration? integration = null;
        try
        {
            probe = new Window { Title = "Brisa · Prueba de avisos" };
            probe.AppWindow.Hide();
            integration = new WindowsIntegration(
                WinRT.Interop.WindowNative.GetWindowHandle(probe),
                TimeProvider.System,
                () => { },
                () => { },
                () => { },
                () => { },
                () => { },
                () => { },
                () => { },
                () => { }
            );
            bool tray = integration.SetTray(true);
            bool accepted = integration.Notify(
                "Brisa · Comprobación silenciosa",
                "Prueba técnica de presentación de avisos de Windows.",
                true
            );
            for (int i = 0; i < 40 && integration.LastNotificationShown == null; i++)
                await Task.Delay(250);
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "brisa-notification-check.json"),
                System.Text.Json.JsonSerializer.Serialize(
                    new
                    {
                        TrayRegistered = tray,
                        Accepted = accepted,
                        Shown = integration.LastNotificationShown != null,
                        Silent = true,
                    }
                )
            );
        }
        catch (Exception e)
        {
            // Deliberate catch-all: any failure becomes the check report.
            File.WriteAllText(
                Path.Combine(AppContext.BaseDirectory, "brisa-notification-check.json"),
                System.Text.Json.JsonSerializer.Serialize(new { Error = e.Message })
            );
        }
        finally
        {
            integration?.Dispose();
            probe?.Close();
            exit();
        }
    }
}
