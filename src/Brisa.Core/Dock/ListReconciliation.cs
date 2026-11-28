namespace Brisa.Core;

/// <summary>
/// The edits that turn a displayed list of row keys into a new one while keeping as many rows
/// mounted in place as possible. Apply it in two passes: detach every key in
/// <see cref="Removed"/> and <see cref="Moved"/>, then attach every entry of
/// <see cref="Placements"/> in order. Keys in <see cref="Unchanged"/> are never detached, so
/// their controls keep focus and their layout.
/// </summary>
public sealed record ListPlan<TKey>(
    IReadOnlyList<TKey> Removed,
    IReadOnlyList<TKey> Moved,
    IReadOnlyList<TKey> Inserted,
    IReadOnlyList<TKey> Unchanged,
    IReadOnlyList<(int Index, TKey Key)> Placements
)
{
    public bool IsEmpty => Removed.Count == 0 && Placements.Count == 0;
}

public static class ListReconciliation
{
    /// <summary>
    /// Plans the row edits from <paramref name="current"/> to <paramref name="next"/>. Kept rows
    /// that already appear in a consistent relative order (the longest such run) stay mounted;
    /// only the other kept rows move.
    /// </summary>
    public static ListPlan<TKey> Plan<TKey>(IReadOnlyList<TKey> current, IReadOnlyList<TKey> next)
        where TKey : notnull
    {
        var target = new Dictionary<TKey, int>(next.Count);
        for (int i = 0; i < next.Count; i++)
            if (!target.TryAdd(next[i], i))
                throw new ArgumentException("Row keys must be unique.", nameof(next));
        var seen = new HashSet<TKey>();
        var removed = new List<TKey>();
        var kept = new List<TKey>();
        foreach (var key in current)
        {
            if (!seen.Add(key))
                throw new ArgumentException("Row keys must be unique.", nameof(current));
            if (target.ContainsKey(key))
                kept.Add(key);
            else
                removed.Add(key);
        }
        var stable = LongestIncreasingRun(kept, target);
        var moved = kept.Where(key => !stable.Contains(key)).ToArray();
        var inserted = next.Where(key => !seen.Contains(key)).ToArray();
        var placements = new List<(int, TKey)>();
        for (int i = 0; i < next.Count; i++)
            if (!stable.Contains(next[i]))
                placements.Add((i, next[i]));
        return new(removed, moved, inserted, kept.Where(stable.Contains).ToArray(), placements);
    }

    /// <summary>Applies a plan to a list of keys; the reference behaviour for UI collections.</summary>
    public static void Apply<TKey>(IList<TKey> list, ListPlan<TKey> plan)
        where TKey : notnull
    {
        foreach (var key in plan.Removed.Concat(plan.Moved))
            list.Remove(key);
        foreach (var (index, key) in plan.Placements)
            list.Insert(index, key);
    }

    static HashSet<TKey> LongestIncreasingRun<TKey>(List<TKey> kept, Dictionary<TKey, int> target)
        where TKey : notnull
    {
        // Patience sorting over target positions: O(n log n) with predecessor links.
        var tails = new List<int>();
        var previous = new int[kept.Count];
        for (int i = 0; i < kept.Count; i++)
        {
            int position = target[kept[i]];
            int low = 0,
                high = tails.Count;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (target[kept[tails[middle]]] < position)
                    low = middle + 1;
                else
                    high = middle;
            }
            previous[i] = low > 0 ? tails[low - 1] : -1;
            if (low == tails.Count)
                tails.Add(i);
            else
                tails[low] = i;
        }
        var stable = new HashSet<TKey>();
        for (int i = tails.Count > 0 ? tails[^1] : -1; i >= 0; i = previous[i])
            stable.Add(kept[i]);
        return stable;
    }
}
