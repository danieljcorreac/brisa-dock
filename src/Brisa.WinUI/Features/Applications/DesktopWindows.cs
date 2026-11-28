using System.Runtime.InteropServices;
using Brisa.Core;
using static Brisa.WinUI.SystemStatsNativeMethods;
using static Brisa.WinUI.WindowNativeMethods;

namespace Brisa.WinUI;

internal static partial class DesktopWindows
{
    // Process-wide cache without an owning instance; cache lifetimes read this time source.
    internal static TimeProvider Clock { get; set; } = TimeProvider.System;

    static string? ProcessAppId(uint pid)
    {
        nint process = OpenProcess(0x1000, false, pid);
        if (process == 0)
            return null;
        try
        {
            return ReadApplicationUserModelId(process);
        }
        finally
        {
            CloseHandle(process);
        }
    }

    static readonly System.Collections.Concurrent.ConcurrentDictionary<
        (nint, uint),
        (DateTimeOffset Stamp, string? Id)
    > identities = new();

    static string? WindowAppId(nint window, uint pid)
    {
        if (
            identities.TryGetValue((window, pid), out var found)
            && Clock.GetLocalNow() - found.Stamp < TimeSpan.FromMinutes(1)
        )
            return found.Id;
        string? id = RecentDocuments.AppId(window, null);
        if (identities.Count > 512)
            identities.Clear();
        identities[(window, pid)] = (Clock.GetLocalNow(), id);
        return id;
    }

    static nint lastForeground;

    static string ProcessPath(uint pid)
    {
        var process = OpenProcess(0x1000, false, pid);
        if (process == 0)
            return "";
        try
        {
            return ReadProcessPath(process);
        }
        finally
        {
            CloseHandle(process);
        }
    }

    static string HostedExecutable(nint frame, uint hostPid)
    {
        string path = "";
        EnumChildWindows(
            frame,
            (child, _) =>
            {
                GetWindowThreadProcessId(child, out uint pid);
                if (pid == 0 || pid == hostPid || pid == Environment.ProcessId)
                    return true;
                string candidate = ProcessPath(pid);
                if (candidate.Length == 0)
                    return true;
                path = candidate;
                return false;
            },
            0
        );
        return path;
    }

    public static nint Foreground
    {
        get
        {
            var hwnd = GetForegroundWindow();
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid != Environment.ProcessId)
                lastForeground = hwnd;
            return lastForeground;
        }
    }

    public static IReadOnlyList<RunningApp> Read()
    {
        List<AppWindowInfo> windows = [];
        Dictionary<uint, string> paths = [];
        // One package identity per process within a read: browsers and Explorer own many windows.
        Dictionary<uint, string?> packages = [];
        string? PackageId(uint pid)
        {
            if (!packages.TryGetValue(pid, out string? id))
                packages[pid] = id = ProcessAppId(pid);
            return id;
        }
        EnumWindows(
            (hwnd, _) =>
            {
                if (!IsWindowVisible(hwnd))
                    return true;
                GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == Environment.ProcessId || pid == 0)
                    return true;
                long style = GetWindowLongPtr(hwnd, -20).ToInt64();
                if ((style & 0x80) != 0 || (GetWindow(hwnd, 4) != 0 && (style & 0x40000) == 0))
                    return true;
                if (DwmGetWindowAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0)
                    return true;
                var title = ReadWindowTitle(hwnd);
                if (title.Length == 0)
                    return true;
                if (!paths.TryGetValue(pid, out string? path))
                {
                    path = ProcessPath(pid);
                    paths[pid] = path;
                }
                if (path.Length == 0)
                    return true;
                string name = System.IO.Path.GetFileNameWithoutExtension(path);
                string? host = null;
                string? packageId = PackageId(pid);
                string? appId = packageId ?? WindowAppId(hwnd, pid);
                if (name.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
                {
                    host = path;
                    path = HostedExecutable(hwnd, pid);
                    EnumChildWindows(
                        hwnd,
                        (child, _) =>
                        {
                            GetWindowThreadProcessId(child, out uint childPid);
                            if (ProcessPath(childPid) == path)
                            {
                                packageId = PackageId(childPid);
                                appId = packageId ?? appId;
                            }
                            return appId == null;
                        },
                        0
                    );
                    if (path.Length == 0)
                        return true;
                    name = System.IO.Path.GetFileNameWithoutExtension(path);
                }
                if (
                    name
                    is "StartMenuExperienceHost"
                        or "ShellExperienceHost"
                        or "SearchHost"
                        or "TextInputHost"
                )
                    return true;
                if (
                    name.Equals("explorer", StringComparison.OrdinalIgnoreCase)
                    && title == "Program Manager"
                )
                    return true;
                string friendly = name.ToLowerInvariant() switch
                {
                    "explorer" => "Explorador de archivos",
                    "chrome" => "Google Chrome",
                    "msedge" => "Microsoft Edge",
                    "claude" => "Claude",
                    "steamwebhelper" => "Steam",
                    _ => name,
                };
                if (appId?.StartsWith("OpenAI.Codex_", StringComparison.OrdinalIgnoreCase) == true)
                    friendly = "Codex";
                windows.Add(
                    new(
                        hwnd.ToInt64(),
                        title,
                        path,
                        friendly,
                        host,
                        appId,
                        SteamApplications.LaunchTarget(path)
                            ?? (
                                packageId == null
                                    ? AppLaunchers.PreferredTarget(path)
                                    : AppTargets.AppsFolder + packageId
                            ),
                        AppLaunchers.Identity(path)
                    )
                );
                return true;
            },
            0
        );
        return RunningApps.Group(windows);
    }

    public static bool MatchesWindow(AppWindowInfo window)
    {
        nint hwnd = (nint)window.Handle;
        if (!IsWindow(hwnd))
            return false;
        GetWindowThreadProcessId(hwnd, out uint pid);
        var process = OpenProcess(0x1000, false, pid);
        if (process == 0)
            return false;
        try
        {
            var path = ReadProcessPath(process);
            if (
                path.Length == 0
                || RunningApps.Key(path)
                    != RunningApps.Key(window.HostExecutable ?? window.Executable)
            )
                return false;
            return window.HostExecutable == null
                || RunningApps.Key(HostedExecutable(hwnd, pid))
                    == RunningApps.Key(window.Executable);
        }
        finally
        {
            CloseHandle(process);
        }
    }

    public static bool RequestClose(AppWindowInfo window) =>
        MatchesWindow(window) && PostMessage((nint)window.Handle, 0x10, 0, 0);

    public static bool Activate(AppWindowInfo window, bool toggle, nint expectedForeground)
    {
        nint hwnd = (nint)window.Handle;
        if (!MatchesWindow(window))
            return false;
        if (toggle && hwnd == expectedForeground && !IsIconic(hwnd))
        {
            ShowWindowAsync(hwnd, 6);
            return true;
        }
        if (IsIconic(hwnd))
            ShowWindowAsync(hwnd, 9);
        return SetForegroundWindow(hwnd);
    }
}
