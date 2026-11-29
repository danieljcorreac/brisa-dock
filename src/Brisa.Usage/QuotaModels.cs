namespace Brisa.Core;

public record QuotaWindow(
    string Label,
    double UsedPercent,
    DateTimeOffset? ResetsAt,
    int? DurationMinutes = null
)
{
    public bool Expired(DateTimeOffset now) => ResetsAt.HasValue && ResetsAt.Value <= now;

    // The provider may return 23:59:59.999 for a midnight boundary. Display
    // minutes rounded up, keeping the exact instant for expiry and alert identity.
    public DateTimeOffset? DisplayReset =>
        ResetsAt is { } reset
        && reset.Ticks % TimeSpan.TicksPerMinute is long remainder
        && remainder != 0
        && reset.Ticks <= DateTimeOffset.MaxValue.Ticks - (TimeSpan.TicksPerMinute - remainder)
            ? reset.AddTicks(TimeSpan.TicksPerMinute - remainder)
            : ResetsAt;
}

public enum ConnectionState
{
    Disconnected,
    Loading,
    Connected,
    Stale,
    Unavailable,
    Error,
}

public enum UsageNotice
{
    None,
    DesktopHistoryMissing,
    DesktopHistoryTooLarge,
    DesktopHistoryUnreadable,
    DesktopHistoryUnsupported,
    DesktopHistoryTooManySamples,
    DesktopHistoryMultipleAccounts,
    DesktopHistoryNoReading,
    DesktopHistoryAvailable,
    DesktopHistoryNoPercentages,
    PreviousReading,
    DesktopSessionExpired,
    DesktopSessionForbidden,
    DesktopRateLimited,
    DesktopRequestFailed,
    DesktopRequestTimedOut,
    DesktopConnectionFailed,
    DesktopSessionWindowsOnly,
    DesktopSessionUnreadable,
    DesktopSessionMissing,
    DesktopSessionNeedsRenewal,
    DesktopSessionAmbiguous,
    CodeBridgeMissing,
    CodeBridgeUnreadable,
    CodeQuotaAvailable,
    CodeQuotaUnavailable,
    DesktopDirectQuotaAvailable,
    DesktopDirectQuotaUnavailable,
    CodexExecutableMissing,
    CodexTimedOut,
    CodexRequestFailed,
    CodexResponseUnavailable,
    CodexPlanWithoutLimits,
    CodexQuotaAvailable,
    CodexQuotaWithoutWindows,
    CodexLoading,

    /// <summary>A Claude Code source was chosen but no reading arrived in time.</summary>
    CodeReadingDelayed,

    /// <summary>A Claude Desktop source was chosen but no reading arrived in time.</summary>
    DesktopReadingDelayed,

    /// <summary>Review fixtures: a connection was requested, but providers are never queried.</summary>
    ReviewNotQueried,
}

public record UsageSnapshot(
    string ProviderId,
    ConnectionState State,
    string Message,
    string Source,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<QuotaWindow> Windows
)
{
    public UsageNotice Notice { get; init; }

    public bool RetainedAfterFailure { get; init; }

    public bool IsPreviousReading =>
        Windows.Count > 0 && State is ConnectionState.Stale or ConnectionState.Error;

    public static UsageSnapshot Empty(string id, string message) =>
        new(id, ConnectionState.Disconnected, message, "", null, []);

    public static UsageSnapshot Empty(string id, UsageNotice notice) =>
        Empty(id, "") with
        {
            Notice = notice,
        };

    public UsageSnapshot WithFreshness(DateTimeOffset now)
    {
        if (State != ConnectionState.Connected)
            return this;
        if (
            !UpdatedAt.HasValue
            || now - UpdatedAt.Value > TimeSpan.FromMinutes(15)
            || Windows.Any(w => w.Expired(now))
        )
            return this with
            {
                State = ConnectionState.Stale,
                Message = "",
                Notice = UsageNotice.PreviousReading,
            };
        return this;
    }
}

public interface IUsageProvider
{
    string Id { get; }
    Task<UsageSnapshot> RefreshAsync(CancellationToken cancellationToken);
}
