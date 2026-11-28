using System.Text.RegularExpressions;

namespace Brisa.Core;

public static partial class AppLauncherPaths
{
    [GeneratedRegex(
        "^\\s*--processStart(?:\\s+|=)(?:\"([^\"]+)\"|([^\\s\"]+))\\s*$",
        RegexOptions.IgnoreCase,
        "en-US"
    )]
    private static partial Regex ProcessStartPattern();

    const string VersionFolderExpression =
        @"^app-[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?(?:-[0-9A-Za-z.-]+)?(?:\+[0-9A-Za-z.-]+)?$";

    [GeneratedRegex(VersionFolderExpression, RegexOptions.IgnoreCase, "en-US")]
    private static partial Regex VersionFolderPattern();

    public const string UpdaterPrefix = "UPDATER|";

    public static string? UpdaterApplication(string launcher, string arguments)
    {
        if (
            !launcher
                .Replace('/', '\\')
                .EndsWith("\\Update.exe", StringComparison.OrdinalIgnoreCase)
            || arguments.Length > 1024
        )
            return null;
        var match = ProcessStartPattern().Match(arguments);
        if (!match.Success)
            return null;
        string name = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
        return
            name.Length is > 4 and <= 200
            && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            && !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c))
            ? name
            : null;
    }

    public static string? UpdaterRoot(string executable)
    {
        string path = executable.Replace('/', '\\');
        int file = path.LastIndexOf('\\');
        if (file <= 0 || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return null;
        int parent = path.LastIndexOf('\\', file - 1);
        if (parent < 0)
            return null;
        string folder = path[(parent + 1)..file];
        bool version = System.Globalization.CultureInfo.CurrentCulture.Name is "en-US" or "es-ES"
            ? VersionFolderPattern().IsMatch(folder)
            // Other cultures keep their own case rules; the generated pattern is pinned to en-US.
            : Regex.IsMatch(folder, VersionFolderExpression, RegexOptions.IgnoreCase);
        return folder.Equals("current", StringComparison.OrdinalIgnoreCase) || version
            ? path[..parent]
            : null;
    }

    public static string UpdaterIdentity(string root, string application) =>
        UpdaterPrefix
        + root.TrimEnd('\\', '/').Replace('/', '\\').ToUpperInvariant()
        + "|"
        + application.ToUpperInvariant();

    // A layout candidate only. The Windows adapter must verify both files and their metadata.
    public static string? DockerLauncher(string executable)
    {
        string path = executable.Replace('/', '\\');
        const string suffix = "\\frontend\\Docker Desktop.exe";
        if (!path.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            return null;
        string root = path[..^suffix.Length];
        if (!root.EndsWith("\\Docker", StringComparison.OrdinalIgnoreCase))
            return null;
        return root + "\\Docker Desktop.exe";
    }
}
