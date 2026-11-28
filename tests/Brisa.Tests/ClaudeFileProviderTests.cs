using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClaudeFileProviderTests
{
    [Theory]
    [InlineData(15, ConnectionState.Connected)]
    [InlineData(16, ConnectionState.Stale)]
    public async Task Evaluates_freshness_against_the_supplied_clock(
        int elapsedMinutes,
        ConnectionState expected
    )
    {
        using var temp = new TemporaryDirectory();
        var token = TestContext.Current.CancellationToken;
        var capturedAt = DateTimeOffset.UnixEpoch;
        await File.WriteAllTextAsync(
            Path.Combine(temp.Path, ClaudeFileProvider.CacheFileName),
            """{"capturedAt":"1970-01-01T00:00:00+00:00","rate_limits":{"five_hour":{"used_percentage":12}}}""",
            token
        );
        var provider = new ClaudeFileProvider(
            temp.Path,
            new FixedClock(capturedAt.AddMinutes(elapsedMinutes))
        );
        var reading = await provider.RefreshAsync(token);
        Assert.Equal(expected, reading.State);
        Assert.Single(reading.Windows);
    }

    sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
