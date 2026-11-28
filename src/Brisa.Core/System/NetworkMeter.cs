namespace Brisa.Core;

/// <summary>Byte counters of one network interface, keyed by its stable id.</summary>
public readonly record struct InterfaceCounters(string Id, long Received, long Sent);

/// <summary>
/// Turns per-interface byte counters into download and upload rates. Counters are kept per
/// interface id, so an adapter or VPN that appears adds nothing until its second sample (its
/// first delta would be its whole history), one that disappears is forgotten, and a counter
/// that goes backwards (a reset) counts as zero. Time is monotonic elapsed time.
/// </summary>
public sealed class NetworkMeter
{
    Dictionary<string, (long Received, long Sent)> previous = [];
    TimeSpan? at;

    public (double Down, double Up) Sample(IEnumerable<InterfaceCounters> counters, TimeSpan now)
    {
        double seconds = at is { } last ? (now - last).TotalSeconds : 0;
        long down = 0,
            up = 0;
        var current = new Dictionary<string, (long Received, long Sent)>();
        foreach (var counter in counters)
        {
            if (!current.TryAdd(counter.Id, (counter.Received, counter.Sent)))
                continue;
            if (!previous.TryGetValue(counter.Id, out var before))
                continue;
            down += Math.Max(0, counter.Received - before.Received);
            up += Math.Max(0, counter.Sent - before.Sent);
        }
        previous = current;
        at = now;
        return seconds > 0 ? (down / seconds, up / seconds) : (0, 0);
    }
}

/// <summary>
/// Steadies a per-second rate for display: a short exponential average, and the shown value
/// changes only when it moves by more than 10 % (or crosses to or from nearly zero).
/// </summary>
public sealed class RateSmoother
{
    const double Weight = .5;
    const double Quiet = 512;
    double? average;

    public double Shown { get; private set; }

    public double Next(double rate)
    {
        rate = double.IsFinite(rate) ? Math.Max(0, rate) : 0;
        average = average is { } value ? value + Weight * (rate - value) : rate;
        double next = average.Value;
        bool quietChange = (next < Quiet) != (Shown < Quiet);
        if (quietChange || Math.Abs(next - Shown) > Math.Max(Shown, Quiet) * .1)
            Shown = next < Quiet / 4 ? 0 : next;
        return Shown;
    }

    public void Reset()
    {
        average = null;
        Shown = 0;
    }
}

/// <summary>
/// A fixed-length history for the network sparkline. Points use a fixed x step with a short
/// history right-aligned, and the vertical scale follows a smoothed peak that rises at once
/// but decays slowly, so the line does not rescale every second.
/// </summary>
public sealed class NetworkGraph(int capacity = 30)
{
    readonly double[] samples = new double[capacity];
    int count,
        next;

    public double Peak { get; private set; } = 1;

    public int Count => count;

    public void Add(double value)
    {
        value = double.IsFinite(value) ? Math.Max(0, value) : 0;
        samples[next] = value;
        next = (next + 1) % capacity;
        count = Math.Min(count + 1, capacity);
        double max = 1;
        for (int i = 0; i < count; i++)
            max = Math.Max(max, samples[i]);
        Peak = max >= Peak ? max : Math.Max(max, Peak * .9);
    }

    /// <summary>The newest sample, or 0 before the first.</summary>
    public double Latest => count == 0 ? 0 : samples[(next - 1 + capacity) % capacity];

    /// <summary>Points from oldest to newest, the newest at <paramref name="width"/>.</summary>
    public IReadOnlyList<(double X, double Y)> Points(double width, double height)
    {
        var points = new (double X, double Y)[count];
        double step = width / Math.Max(1, capacity - 1);
        int start = (next - count + capacity) % capacity;
        for (int i = 0; i < count; i++)
        {
            double value = samples[(start + i) % capacity];
            double x = width - (count - 1 - i) * step;
            points[i] = (x, height - height * Math.Min(1, value / Peak));
        }
        return points;
    }

    public void Clear()
    {
        count = next = 0;
        Peak = 1;
    }
}
