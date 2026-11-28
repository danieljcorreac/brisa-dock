using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class UsagePollScheduleTests
{
    [Fact]
    public void Network_providers_have_independent_initial_budgets()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(
            poll.TryStart("claude-direct", pollTime, TimeSpan.FromMinutes(5), false)
                && poll.TryStart("codex", pollTime, TimeSpan.FromMinutes(5), false),
            "Claude and Codex have independent initial polling budgets"
        );
    }

    [Fact]
    public void In_flight_refresh_cannot_queue_a_duplicate()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("codex", pollTime, TimeSpan.FromMinutes(5), false));
        Assert.True(
            !poll.TryStart("codex", pollTime.AddMinutes(10), TimeSpan.FromMinutes(5), true),
            "In-flight quota refresh cannot queue a duplicate even after its interval"
        );
    }

    [Fact]
    public void Ticks_and_early_automatic_refreshes_do_not_trigger_quota_queries()
    {
        var (poll, pollTime) = CompletedNetworkPolls();
        Assert.True(
            !poll.TryStart("codex", pollTime.AddSeconds(1), TimeSpan.FromMinutes(5), true)
                && !poll.TryStart("codex", pollTime.AddMinutes(2), TimeSpan.FromMinutes(5), false),
            "One-second ticks and early automatic refreshes do not trigger quota queries"
        );
    }

    [Fact]
    public void Manual_refresh_becomes_available_after_thirty_seconds_for_its_provider_only()
    {
        var (poll, pollTime) = CompletedNetworkPolls();
        Assert.True(
            poll.TryStart("codex", pollTime.AddSeconds(30), TimeSpan.FromMinutes(5), true)
                && !poll.TryStart(
                    "claude-direct",
                    pollTime.AddSeconds(30),
                    TimeSpan.FromMinutes(5),
                    false
                ),
            "Manual Codex refresh becomes available after thirty seconds without refreshing Claude"
        );
    }

    [Fact]
    public void Automatic_refresh_becomes_due_at_its_five_minute_boundary()
    {
        var (poll, pollTime) = CompletedNetworkPolls();
        Assert.True(
            poll.TryStart("claude-direct", pollTime.AddMinutes(5), TimeSpan.FromMinutes(5), false),
            "Automatic quota refresh becomes due at its five-minute boundary"
        );
    }

    [Fact]
    public void Rate_limit_backoff_postpones_automatic_refresh()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("claude-direct", pollTime, TimeSpan.FromMinutes(5), false));
        poll.Complete("claude-direct");
        poll.SetAutomaticDue("claude-direct", pollTime.AddMinutes(20));
        Assert.True(
            !poll.TryStart(
                "claude-direct",
                pollTime.AddMinutes(10),
                TimeSpan.FromMinutes(5),
                false
            ),
            "Provider rate-limit backoff also postpones its automatic scheduling"
        );
    }

    [Fact]
    public void File_only_polling_has_its_own_initial_budget()
    {
        var poll = new UsagePollSchedule();
        Assert.True(
            poll.TryStart("local-file", DateTimeOffset.UnixEpoch, TimeSpan.FromSeconds(30), false),
            "Local bridge polling uses its own file-only interval"
        );
    }

    [Fact]
    public void File_only_polling_waits_thirty_seconds()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("local-file", pollTime, TimeSpan.FromSeconds(30), false));
        poll.Complete("local-file");
        Assert.True(
            !poll.TryStart("local-file", pollTime.AddSeconds(29), TimeSpan.FromSeconds(30), false)
                && poll.TryStart(
                    "local-file",
                    pollTime.AddSeconds(30),
                    TimeSpan.FromSeconds(30),
                    false
                ),
            "Local file polling waits thirty seconds without involving network providers"
        );
    }

    /// <summary>Both network providers have started and completed their first refresh.</summary>
    static (UsagePollSchedule Poll, DateTimeOffset Start) CompletedNetworkPolls()
    {
        var pollTime = DateTimeOffset.UnixEpoch;
        var poll = new UsagePollSchedule();
        Assert.True(poll.TryStart("claude-direct", pollTime, TimeSpan.FromMinutes(5), false));
        Assert.True(poll.TryStart("codex", pollTime, TimeSpan.FromMinutes(5), false));
        poll.Complete("codex");
        poll.Complete("claude-direct");
        return (poll, pollTime);
    }
}
