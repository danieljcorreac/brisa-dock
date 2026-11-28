namespace Brisa.Core;

/// <summary>What a local Claude source holds on this computer, as read without any request.</summary>
public enum ClaudeLocalReading
{
    /// <summary>The file the source writes does not exist.</summary>
    Missing,

    /// <summary>The file exists but could not be read.</summary>
    Unreadable,

    /// <summary>The file was read but holds no quota percentages.</summary>
    WithoutQuota,

    /// <summary>The file holds quota percentages (current or previous).</summary>
    Available,
}

/// <summary>The one next step a connection attempt leaves for the user.</summary>
public enum ClaudeConnectStep
{
    /// <summary>Nothing to do: a source was chosen and explains its own state.</summary>
    None,

    /// <summary>No local reading anywhere: set up the Claude Code bridge (or open Desktop).</summary>
    SetUpBridge,

    /// <summary>No local reading and no bridge in this installation: install or open Desktop.</summary>
    InstallDesktop,

    /// <summary>
    /// Desktop would be chosen, but it has a direct query consented earlier while another source
    /// is in use; resuming it sends requests, so the user chooses it explicitly.
    /// </summary>
    ConfirmDesktop,
}

/// <summary>Local facts a connection attempt decides from. Gathering them sends nothing.</summary>
public readonly record struct ClaudeConnectProbe(
    ClaudeLocalReading Bridge,
    ClaudeLocalReading Desktop,
    bool BridgeInstalled,
    bool DesktopDirectConsented,
    ClaudeSource Current
);

/// <summary>The source to use (null keeps the current one) and the step left for the user.</summary>
public readonly record struct ClaudeConnectPlan(ClaudeSource? Source, ClaudeConnectStep Step);

/// <summary>Where a connection attempt stands while its first reading is awaited.</summary>
public enum ClaudeConnectProgress
{
    Waiting,
    Settled,
    TimedOut,
}

/// <summary>
/// The single "connect Claude" decision. Order: a Claude Code bridge reading, then Claude
/// Desktop's local history, then guidance. It only ever picks a local source; it never turns on
/// the Desktop direct query, and it does not resume one consented earlier unless Desktop is
/// already the source in use.
/// </summary>
public static class ClaudeConnection
{
    /// <summary>
    /// How long a connection may wait for its first reading before the panel names the reason.
    /// Longer than the 30-second manual budget, so a blocked check can run once more.
    /// </summary>
    public static readonly TimeSpan ReadingDeadline = TimeSpan.FromSeconds(35);

    /// <summary>What a local provider's snapshot says about its source.</summary>
    public static ClaudeLocalReading Classify(UsageSnapshot snapshot) =>
        snapshot.Windows.Count > 0 ? ClaudeLocalReading.Available
        : snapshot.Notice is UsageNotice.CodeBridgeMissing or UsageNotice.DesktopHistoryMissing
            ? ClaudeLocalReading.Missing
        : snapshot.State == ConnectionState.Error ? ClaudeLocalReading.Unreadable
        : ClaudeLocalReading.WithoutQuota;

    public static ClaudeConnectPlan Decide(ClaudeConnectProbe probe)
    {
        if (probe.Bridge == ClaudeLocalReading.Available)
            return new(ClaudeSource.Code, ClaudeConnectStep.None);
        if (probe.Desktop == ClaudeLocalReading.Available)
            return Desktop(probe, ClaudeConnectStep.None);
        // A bridge or a Desktop history that exists explains its own state once chosen.
        if (probe.Bridge != ClaudeLocalReading.Missing)
            return new(ClaudeSource.Code, ClaudeConnectStep.None);
        if (probe.Desktop != ClaudeLocalReading.Missing)
            return Desktop(probe, ClaudeConnectStep.None);
        // Nothing on this computer yet: wait on the source that can still appear and guide.
        return probe.BridgeInstalled
            ? new(ClaudeSource.Code, ClaudeConnectStep.SetUpBridge)
            : Desktop(probe, ClaudeConnectStep.InstallDesktop);
    }

    static ClaudeConnectPlan Desktop(ClaudeConnectProbe probe, ClaudeConnectStep step) =>
        probe.DesktopDirectConsented && probe.Current != ClaudeSource.Desktop
            ? new(null, ClaudeConnectStep.ConfirmDesktop)
            : new(ClaudeSource.Desktop, step);

    /// <summary>Whether the source is read from a local file (no request leaves the computer).</summary>
    public static bool ReadsLocally(ClaudeSource source, bool direct) =>
        source == ClaudeSource.Code || source == ClaudeSource.Desktop && !direct;

    /// <summary>A snapshot with nothing to show yet and no reason given: still awaiting a read.</summary>
    public static bool Pending(UsageSnapshot snapshot) =>
        snapshot.Windows.Count == 0
        && snapshot.Notice == UsageNotice.None
        && snapshot.State is ConnectionState.Disconnected or ConnectionState.Loading;

    public static ClaudeConnectProgress Progress(
        UsageSnapshot current,
        DateTimeOffset startedAt,
        DateTimeOffset now
    ) =>
        !Pending(current) ? ClaudeConnectProgress.Settled
        : now - startedAt >= ReadingDeadline ? ClaudeConnectProgress.TimedOut
        : ClaudeConnectProgress.Waiting;

    /// <summary>The reason shown when a connection got no reading within the deadline.</summary>
    public static UsageSnapshot NoReading(ClaudeSource source) =>
        new(WidgetIds.Claude, ConnectionState.Error, "", "", null, [])
        {
            Notice =
                source == ClaudeSource.Desktop
                    ? UsageNotice.DesktopReadingDelayed
                    : UsageNotice.CodeReadingDelayed,
        };
}
