namespace Brisa.Core;

public sealed class WidgetCadence
{
    readonly Dictionary<string, TimeSpan> scheduled = new(StringComparer.Ordinal);

    public bool ShouldTick(string id, TimeSpan now, TimeSpan interval, bool immediate = false)
    {
        if (immediate)
            return true;
        if (scheduled.TryGetValue(id, out var previous) && now - previous < interval)
            return false;
        scheduled[id] = now;
        return true;
    }

    public void Reset() => scheduled.Clear();

    public void Reset(string id) => scheduled.Remove(id);
}
