using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class QuotaAlertTests
{
    [Theory]
    [InlineData(84, 5, false, false)]
    [InlineData(85, 5, false, true)]
    [InlineData(85, 5, true, false)]
    [InlineData(100, null, false, false)]
    [InlineData(100, 0, false, false)]
    public void Alerts_require_a_current_window_at_threshold_not_already_delivered(
        double used,
        int? resetMinutes,
        bool delivered,
        bool expected
    )
    {
        var now = DateTimeOffset.UnixEpoch;
        var window = new QuotaWindow(
            "Fixture",
            used,
            resetMinutes is { } minutes ? now.AddMinutes(minutes) : null
        );
        var snapshot = new UsageSnapshot(
            WidgetIds.Claude,
            ConnectionState.Connected,
            "",
            "",
            now,
            [window]
        );
        string[] history = delivered ? [UsageHistory.AlertKey(snapshot.ProviderId, window)] : [];
        Assert.Equal(expected, UsageHistory.PendingAlerts(snapshot, now, 85, history).Any());
    }
}
