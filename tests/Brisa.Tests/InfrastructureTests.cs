using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class InfrastructureTests
{
    [Fact]
    public async Task A_slow_source_does_not_delay_an_independent_source()
    {
        using var source = new PendingSource();
        var jobs = new BackgroundWork(UnexpectedError);
        var slowJob = jobs.RunAsync("slow", source.Run, TestContext.Current.CancellationToken);
        bool fastRan = false;
        await jobs.RunAsync(
            "fast",
            _ =>
            {
                fastRan = true;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken
        );
        Assert.True(
            fastRan && !slowJob.IsCompleted && jobs.RunningCount == 1,
            "A slow background source does not delay an independent source"
        );
        source.Dispose();
        await slowJob;
    }

    [Fact]
    public async Task An_in_flight_source_is_not_started_twice()
    {
        using var source = new PendingSource();
        var jobs = new BackgroundWork(UnexpectedError);
        var slowJob = jobs.RunAsync("slow", source.Run, TestContext.Current.CancellationToken);
        await jobs.RunAsync("slow", source.Run, TestContext.Current.CancellationToken);
        Assert.Equal(1, source.Calls);
        source.Dispose();
        await slowJob;
    }

    [Fact]
    public async Task A_completed_source_releases_its_slot()
    {
        var jobs = new BackgroundWork(UnexpectedError);
        await jobs.RunAsync(
            "completed",
            _ => Task.CompletedTask,
            TestContext.Current.CancellationToken
        );
        Assert.Equal(0, jobs.RunningCount);
    }

    [Fact]
    public async Task A_failed_source_is_reported_and_can_start_again()
    {
        var backgroundErrors = new List<string>();
        var jobs = new BackgroundWork(
            (key, error) => backgroundErrors.Add(key + ":" + error.GetType().Name)
        );
        await jobs.RunAsync(
            "fault",
            _ => Task.FromException(new IOException("isolated failure")),
            TestContext.Current.CancellationToken
        );
        bool recovered = false;
        await jobs.RunAsync(
            "fault",
            _ =>
            {
                recovered = true;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken
        );
        Assert.True(
            backgroundErrors.SequenceEqual(new[] { "fault:IOException" }) && jobs.RunningCount == 0,
            "A failed source is reported and can recover on a later tick"
        );
        Assert.True(recovered);
    }

    [Fact]
    public async Task A_cancelled_lifetime_prevents_new_jobs()
    {
        using var stoppedJobs = new CancellationTokenSource();
        var jobs = new BackgroundWork(UnexpectedError);
        stoppedJobs.Cancel();
        bool ran = false;
        await jobs.RunAsync(
            "stopped",
            _ =>
            {
                ran = true;
                return Task.CompletedTask;
            },
            stoppedJobs.Token
        );
        Assert.False(ran);
    }

    [Fact]
    public async Task Cancellation_releases_a_pending_source_without_reporting_an_error()
    {
        using var cancelledJob = new CancellationTokenSource();
        var jobs = new BackgroundWork(UnexpectedError);
        var pending = jobs.RunAsync(
            "cancel",
            token => Task.Delay(Timeout.InfiniteTimeSpan, token),
            cancelledJob.Token
        );
        cancelledJob.Cancel();
        await pending;
        Assert.Equal(0, jobs.RunningCount);
    }

    [Fact]
    public void Computes_network_rates_from_counter_deltas_and_elapsed_time()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1000);
        var networkMeter = new NetworkMeter();
        networkMeter.Sample(1000, 500, start);
        var networkRate = networkMeter.Sample(3000, 1500, start.AddSeconds(2));
        Assert.True(
            networkRate.Down == 1000 && networkRate.Up == 500,
            "Network rate is byte deltas divided by elapsed time"
        );
    }

    [Fact]
    public void Resetting_adapter_counters_does_not_create_negative_rates()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1000);
        var networkMeter = new NetworkMeter();
        networkMeter.Sample(1000, 500, start);
        Assert.Equal(0, networkMeter.Sample(0, 0, start.AddSeconds(1)).Down);
    }

    static void UnexpectedError(string key, Exception error) => Assert.Fail($"{key}: {error}");

    sealed class PendingSource : IDisposable
    {
        readonly TaskCompletionSource completed = new(
            TaskCreationOptions.RunContinuationsAsynchronously
        );
        public int Calls { get; private set; }

        public Task Run(CancellationToken token)
        {
            Calls++;
            return completed.Task.WaitAsync(token);
        }

        public void Dispose() => completed.TrySetResult();
    }
}
