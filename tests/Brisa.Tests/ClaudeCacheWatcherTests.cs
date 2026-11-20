using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClaudeCacheWatcherTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Notifies_after_an_atomic_cache_write(bool existing)
    {
        using var temp = new TemporaryDirectory();
        var token = TestContext.Current.CancellationToken;
        string cache = Path.Combine(temp.Path, ClaudeFileProvider.CacheFileName);
        string staged = Path.Combine(temp.Path, "staged.json");
        if (existing)
            await File.WriteAllTextAsync(cache, "previous", token);
        await File.WriteAllTextAsync(staged, "current", token);
        using var watch = new ClaudeCacheWatcher(temp.Path);
        File.Move(staged, cache, overwrite: existing);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(5));
        while (watch.Version == 0 && watch.Failure == null)
            await Task.Delay(20, timeout.Token);
        Assert.Null(watch.Failure);
        Assert.Equal("current", await File.ReadAllTextAsync(cache, token));
    }
}
