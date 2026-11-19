namespace Brisa.WinUI;

internal sealed class LaunchOptions
{
    const string PackagePrefix = "--check-package=";
    readonly HashSet<string> flags;

    public static LaunchOptions Current { get; } = new(Environment.GetCommandLineArgs());

    LaunchOptions(string[] args)
    {
        flags = new(args, StringComparer.Ordinal);
        CheckPackage = args.FirstOrDefault(arg =>
            arg.StartsWith(PackagePrefix, StringComparison.Ordinal)
        )?[PackagePrefix.Length..];
    }

    public string? CheckPackage { get; }
    public bool CheckVisual => Has("--check-visual");
    public bool ReviewFixtures => CheckVisual && Has("--review-fixtures");
    public bool Diagnostics => Has("--diagnostics");
    public bool Endurance => CheckVisual && Has("--endurance");
    public bool CheckTrayPlacement => Has("--check-tray-placement");
    public bool ReviewTrayMenu => Has("--review-tray-menu");
    public bool CheckReservation => Has("--check-reservation");
    public bool CheckLaunchers => Has("--check-launchers");
    public bool CheckApps => Has("--check-apps");
    public bool CheckRecovery => Has("--check-recovery");
    public bool CheckNotification => Has("--check-notification");
    public bool CheckRecents => Has("--check-recents");
    public bool CheckAudio => Has("--check-audio");

    public bool Has(string flag) => flags.Contains(flag);
}
