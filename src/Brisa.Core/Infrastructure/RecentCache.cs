namespace Brisa.Core;

/// <summary>
/// A bounded cache that keeps the most recently used entries. Instead of clearing everything
/// when full, it drops the least recently used entry. A value marked as failed is kept for
/// <c>failureRetry</c> (so a missing icon is not re-extracted on every rebuild) and then read
/// again. Times are elapsed times from the caller's clock. Not thread-safe: lock around it.
/// </summary>
public sealed class RecentCache<TKey, TValue>
    where TKey : notnull
{
    readonly record struct Entry(TKey Key, TValue Value, bool Failed, TimeSpan Stamp);

    readonly int capacity;
    readonly TimeSpan failureRetry;
    readonly Dictionary<TKey, LinkedListNode<Entry>> entries;
    readonly LinkedList<Entry> order = new();

    public RecentCache(
        int capacity,
        TimeSpan failureRetry,
        IEqualityComparer<TKey>? comparer = null
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        this.capacity = capacity;
        this.failureRetry = failureRetry;
        entries = new(comparer);
    }

    public int Count => entries.Count;

    public bool TryGet(TKey key, TimeSpan now, out TValue value)
    {
        if (entries.TryGetValue(key, out var node))
        {
            if (node.Value.Failed && now - node.Value.Stamp >= failureRetry)
            {
                Remove(node);
            }
            else
            {
                order.Remove(node);
                order.AddFirst(node);
                value = node.Value.Value;
                return true;
            }
        }
        value = default!;
        return false;
    }

    public void Set(TKey key, TValue value, TimeSpan now)
    {
        if (entries.TryGetValue(key, out var existing))
            Remove(existing);
        entries[key] = order.AddFirst(new Entry(key, value, false, now));
        while (entries.Count > capacity && order.Last is { } oldest)
            Remove(oldest);
    }

    /// <summary>
    /// Marks <paramref name="key"/> as failed from <paramref name="now"/>, if it still holds
    /// <paramref name="value"/> (a newer value for the key is left alone).
    /// </summary>
    public void MarkFailed(TKey key, TValue value, TimeSpan now)
    {
        if (
            entries.TryGetValue(key, out var node)
            && EqualityComparer<TValue>.Default.Equals(node.Value.Value, value)
        )
            node.Value = node.Value with { Failed = true, Stamp = now };
    }

    void Remove(LinkedListNode<Entry> node)
    {
        entries.Remove(node.Value.Key);
        order.Remove(node);
    }
}
