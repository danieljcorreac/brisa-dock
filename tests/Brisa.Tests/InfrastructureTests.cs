using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class InfrastructureTests
{
    [Fact]
    public async Task Coordinates_independent_background_work()
    {
        var backgroundErrors = new List<string>();
        var jobs = new BackgroundWork(
            (key, error) => backgroundErrors.Add(key + ":" + error.GetType().Name)
        );
        var slowGate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int slowCalls = 0;
        bool fastRan = false;
        var slowJob = jobs.RunAsync(
            "slow",
            _ =>
            {
                slowCalls++;
                return slowGate.Task;
            },
            TestContext.Current.CancellationToken
        );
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
        await jobs.RunAsync(
            "slow",
            _ =>
            {
                slowCalls++;
                return Task.CompletedTask;
            },
            TestContext.Current.CancellationToken
        );
        Assert.True(slowCalls == 1, "Background ticks cannot duplicate an in-flight source");
        slowGate.SetResult();
        await slowJob;
        Assert.True(jobs.RunningCount == 0, "Completed background sources release their slot");
        await jobs.RunAsync(
            "fault",
            _ => Task.FromException(new IOException("isolated failure")),
            TestContext.Current.CancellationToken
        );
        await jobs.RunAsync(
            "fault",
            _ => Task.CompletedTask,
            TestContext.Current.CancellationToken
        );
        Assert.True(
            backgroundErrors.SequenceEqual(new[] { "fault:IOException" }) && jobs.RunningCount == 0,
            "A failed source is reported and can recover on a later tick"
        );
        using (var stoppedJobs = new CancellationTokenSource())
        {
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
            Assert.True(!ran, "Closing the app prevents new background work");
        }
        using (var cancelledJob = new CancellationTokenSource())
        {
            var pending = jobs.RunAsync(
                "cancel",
                token => Task.Delay(Timeout.InfiniteTimeSpan, token),
                cancelledJob.Token
            );
            cancelledJob.Cancel();
            await pending;
            Assert.True(
                jobs.RunningCount == 0 && backgroundErrors.Count == 1,
                "Cancellation releases a pending source without reporting a shutdown error"
            );
        }
    }

    [Fact]
    public void Computes_network_rates()
    {
        var start = DateTimeOffset.FromUnixTimeSeconds(1000);
        var networkMeter = new NetworkMeter();
        networkMeter.Sample(1000, 500, start);
        var networkRate = networkMeter.Sample(3000, 1500, start.AddSeconds(2));
        Assert.True(
            networkRate.Down == 1000 && networkRate.Up == 500,
            "Network rate is byte deltas divided by elapsed time"
        );
        Assert.True(
            networkMeter.Sample(0, 0, start.AddSeconds(3)).Down == 0,
            "Adapter counter reset never creates negative network speed"
        );
    }
}
