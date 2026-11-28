using Microsoft.UI.Dispatching;

namespace Brisa.WinUI;

/// <summary>
/// Coalesces rapid writes such as slider drags: the first value is written at once, later
/// values within the interval are merged and only the last one is written when it elapses.
/// </summary>
internal sealed class CoalescedWrite
{
    readonly DispatcherQueueTimer timer;
    readonly Action<double> write;
    double? pending;

    public CoalescedWrite(Action<double> write, int milliseconds = 40)
    {
        this.write = write;
        timer = DispatcherQueue.GetForCurrentThread().CreateTimer();
        timer.Interval = TimeSpan.FromMilliseconds(milliseconds);
        timer.IsRepeating = false;
        timer.Tick += (_, _) => Flush();
    }

    /// <summary>True while a write happened within the interval or one is waiting.</summary>
    public bool Busy => timer.IsRunning || pending.HasValue;

    public void Set(double value)
    {
        if (timer.IsRunning)
        {
            pending = value;
            return;
        }
        write(value);
        timer.Start();
    }

    void Flush()
    {
        if (pending is not { } value)
            return;
        pending = null;
        write(value);
        timer.Start();
    }

    /// <summary>Writes any waiting value now and stops the timer.</summary>
    public void Complete()
    {
        timer.Stop();
        if (pending is { } value)
        {
            pending = null;
            write(value);
        }
    }
}
