using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class RecentCacheTests
{
    static readonly TimeSpan Retry = TimeSpan.FromMinutes(5);

    static RecentCache<string, string> Cache(int capacity = 2) => new(capacity, Retry);

    [Fact]
    public void A_stored_value_is_found()
    {
        var cache = Cache();
        cache.Set("a", "A", TimeSpan.Zero);
        Assert.True(cache.TryGet("a", TimeSpan.Zero, out var value) && value == "A");
    }

    [Fact]
    public void A_full_cache_drops_the_least_recently_used_entry()
    {
        var cache = Cache();
        cache.Set("a", "A", TimeSpan.Zero);
        cache.Set("b", "B", TimeSpan.Zero);
        cache.TryGet("a", TimeSpan.Zero, out _);
        cache.Set("c", "C", TimeSpan.Zero);
        Assert.False(cache.TryGet("b", TimeSpan.Zero, out _));
    }

    [Fact]
    public void A_full_cache_keeps_recently_used_entries()
    {
        var cache = Cache();
        cache.Set("a", "A", TimeSpan.Zero);
        cache.Set("b", "B", TimeSpan.Zero);
        cache.TryGet("a", TimeSpan.Zero, out _);
        cache.Set("c", "C", TimeSpan.Zero);
        Assert.True(
            cache.TryGet("a", TimeSpan.Zero, out _) && cache.TryGet("c", TimeSpan.Zero, out _)
        );
    }

    [Fact]
    public void A_failure_is_kept_until_the_retry_time()
    {
        var cache = Cache();
        cache.Set("a", "A", TimeSpan.Zero);
        cache.MarkFailed("a", "A", TimeSpan.FromMinutes(1));
        Assert.True(cache.TryGet("a", TimeSpan.FromMinutes(5), out _));
    }

    [Fact]
    public void A_failure_is_read_again_after_the_retry_time()
    {
        var cache = Cache();
        cache.Set("a", "A", TimeSpan.Zero);
        cache.MarkFailed("a", "A", TimeSpan.FromMinutes(1));
        Assert.False(cache.TryGet("a", TimeSpan.FromMinutes(6), out _));
    }

    [Fact]
    public void Marking_a_replaced_value_as_failed_leaves_the_new_one()
    {
        var cache = Cache();
        cache.Set("a", "old", TimeSpan.Zero);
        cache.Set("a", "new", TimeSpan.Zero);
        cache.MarkFailed("a", "old", TimeSpan.Zero);
        Assert.True(cache.TryGet("a", TimeSpan.FromHours(1), out var value) && value == "new");
    }

    [Fact]
    public void Replacing_a_value_does_not_grow_the_cache()
    {
        var cache = Cache();
        cache.Set("a", "A", TimeSpan.Zero);
        cache.Set("a", "A2", TimeSpan.Zero);
        Assert.Equal(1, cache.Count);
    }
}
