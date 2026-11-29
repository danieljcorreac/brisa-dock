using Brisa.Core;
using Xunit;
using R = Brisa.Core.ClaudeLocalReading;

namespace Brisa.Tests;

public sealed class ClaudeConnectionTests
{
    static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.FromHours(1));

    static ClaudeConnectProbe Probe(
        R bridge,
        R desktop,
        bool installed = true,
        bool consented = false,
        ClaudeSource current = ClaudeSource.Code
    ) => new(bridge, desktop, installed, consented, current);

    [Theory]
    // A working bridge reading wins over everything else.
    [InlineData(R.Available, R.Available, ClaudeSource.Code, ClaudeConnectStep.None)]
    [InlineData(R.Available, R.Missing, ClaudeSource.Code, ClaudeConnectStep.None)]
    // Otherwise Desktop's local reading.
    [InlineData(R.Missing, R.Available, ClaudeSource.Desktop, ClaudeConnectStep.None)]
    [InlineData(R.WithoutQuota, R.Available, ClaudeSource.Desktop, ClaudeConnectStep.None)]
    [InlineData(R.Unreadable, R.Available, ClaudeSource.Desktop, ClaudeConnectStep.None)]
    // Without readings, a source whose file exists explains itself: the bridge first.
    [InlineData(R.WithoutQuota, R.WithoutQuota, ClaudeSource.Code, ClaudeConnectStep.None)]
    [InlineData(R.Unreadable, R.Missing, ClaudeSource.Code, ClaudeConnectStep.None)]
    [InlineData(R.Missing, R.Unreadable, ClaudeSource.Desktop, ClaudeConnectStep.None)]
    [InlineData(R.Missing, R.WithoutQuota, ClaudeSource.Desktop, ClaudeConnectStep.None)]
    // Nothing at all: wait on the bridge and guide its setup.
    [InlineData(R.Missing, R.Missing, ClaudeSource.Code, ClaudeConnectStep.SetUpBridge)]
    public void Connecting_prefers_the_bridge_then_desktop_then_guidance(
        R bridge,
        R desktop,
        ClaudeSource source,
        ClaudeConnectStep step
    ) =>
        Assert.Equal(
            new ClaudeConnectPlan(source, step),
            ClaudeConnection.Decide(Probe(bridge, desktop))
        );

    [Fact]
    public void Without_a_bundled_bridge_nothing_found_points_to_desktop() =>
        Assert.Equal(
            new ClaudeConnectPlan(ClaudeSource.Desktop, ClaudeConnectStep.InstallDesktop),
            ClaudeConnection.Decide(Probe(R.Missing, R.Missing, installed: false))
        );

    [Theory]
    [InlineData(ClaudeSource.Code)]
    [InlineData(ClaudeSource.Off)]
    public void A_consented_direct_query_is_never_resumed_by_switching_to_desktop(
        ClaudeSource current
    ) =>
        Assert.Equal(
            new ClaudeConnectPlan(null, ClaudeConnectStep.ConfirmDesktop),
            ClaudeConnection.Decide(
                Probe(R.Missing, R.Available, consented: true, current: current)
            )
        );

    [Fact]
    public void Desktop_already_in_use_keeps_its_consented_query() =>
        Assert.Equal(
            new ClaudeConnectPlan(ClaudeSource.Desktop, ClaudeConnectStep.None),
            ClaudeConnection.Decide(
                Probe(R.Missing, R.Available, consented: true, current: ClaudeSource.Desktop)
            )
        );

    [Fact]
    public void A_bridge_reading_wins_even_with_a_consented_direct_query() =>
        Assert.Equal(
            new ClaudeConnectPlan(ClaudeSource.Code, ClaudeConnectStep.None),
            ClaudeConnection.Decide(
                Probe(R.Available, R.Available, consented: true, current: ClaudeSource.Desktop)
            )
        );

    [Fact]
    public void Nothing_found_without_a_bridge_does_not_resume_a_consented_query() =>
        Assert.Equal(
            new ClaudeConnectPlan(null, ClaudeConnectStep.ConfirmDesktop),
            ClaudeConnection.Decide(Probe(R.Missing, R.Missing, installed: false, consented: true))
        );

    public static TheoryData<UsageSnapshot, R> Snapshots =>
        new()
        {
            {
                new(WidgetIds.Claude, ConnectionState.Connected, "", "", Now, [Window()]),
                R.Available
            },
            { new(WidgetIds.Claude, ConnectionState.Stale, "", "", Now, [Window()]), R.Available },
            { UsageSnapshot.Empty(WidgetIds.Claude, UsageNotice.CodeBridgeMissing), R.Missing },
            {
                new(WidgetIds.Claude, ConnectionState.Unavailable, "", "", null, [])
                {
                    Notice = UsageNotice.DesktopHistoryMissing,
                },
                R.Missing
            },
            {
                new(WidgetIds.Claude, ConnectionState.Error, "", "", null, [])
                {
                    Notice = UsageNotice.CodeBridgeUnreadable,
                },
                R.Unreadable
            },
            {
                new(WidgetIds.Claude, ConnectionState.Unavailable, "", "", null, [])
                {
                    Notice = UsageNotice.DesktopHistoryNoReading,
                },
                R.WithoutQuota
            },
        };

    static QuotaWindow Window() => new(QuotaWindows.Week, 40, null, 10080);

    [Theory]
    [MemberData(nameof(Snapshots))]
    public void Local_snapshots_classify_their_source(UsageSnapshot snapshot, R expected) =>
        Assert.Equal(expected, ClaudeConnection.Classify(snapshot));

    static UsageSnapshot Loading =>
        UsageSnapshot.Empty(WidgetIds.Claude, "") with
        {
            State = ConnectionState.Loading,
        };

    [Fact]
    public void A_connection_waits_for_its_reading_until_the_deadline() =>
        Assert.Equal(
            ClaudeConnectProgress.Waiting,
            ClaudeConnection.Progress(
                Loading,
                Now,
                Now + ClaudeConnection.ReadingDeadline - TimeSpan.FromSeconds(1)
            )
        );

    [Fact]
    public void A_connection_without_a_reading_times_out_at_the_deadline() =>
        Assert.Equal(
            ClaudeConnectProgress.TimedOut,
            ClaudeConnection.Progress(Loading, Now, Now + ClaudeConnection.ReadingDeadline)
        );

    [Fact]
    public void A_pending_snapshot_without_a_reason_also_times_out() =>
        Assert.Equal(
            ClaudeConnectProgress.TimedOut,
            ClaudeConnection.Progress(
                UsageSnapshot.Empty(WidgetIds.Claude, ""),
                Now,
                Now.AddMinutes(5)
            )
        );

    [Fact]
    public void A_reason_settles_a_connection() =>
        Assert.Equal(
            ClaudeConnectProgress.Settled,
            ClaudeConnection.Progress(
                UsageSnapshot.Empty(WidgetIds.Claude, UsageNotice.CodeBridgeMissing),
                Now,
                Now
            )
        );

    [Fact]
    public void A_reading_settles_a_connection() =>
        Assert.Equal(
            ClaudeConnectProgress.Settled,
            ClaudeConnection.Progress(
                new(WidgetIds.Claude, ConnectionState.Connected, "", "", Now, [Window()]),
                Now,
                Now
            )
        );

    [Theory]
    [InlineData(ClaudeSource.Code, UsageNotice.CodeReadingDelayed)]
    [InlineData(ClaudeSource.Desktop, UsageNotice.DesktopReadingDelayed)]
    public void A_timed_out_connection_names_its_source(ClaudeSource source, UsageNotice notice)
    {
        var snapshot = ClaudeConnection.NoReading(source);

        Assert.Equal(notice, snapshot.Notice);
        Assert.Equal(QuotaDisplayState.Error, QuotaDisplay.StateOf(snapshot, Now));
        Assert.False(ClaudeConnection.Pending(snapshot));
    }

    [Theory]
    [InlineData(ClaudeSource.Code, false, true)]
    [InlineData(ClaudeSource.Desktop, false, true)]
    [InlineData(ClaudeSource.Desktop, true, false)]
    [InlineData(ClaudeSource.Off, false, false)]
    public void Only_file_sources_read_locally(ClaudeSource source, bool direct, bool expected) =>
        Assert.Equal(expected, ClaudeConnection.ReadsLocally(source, direct));
}
