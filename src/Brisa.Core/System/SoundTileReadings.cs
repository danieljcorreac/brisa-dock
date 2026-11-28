namespace Brisa.Core;

/// <summary>A read-only reading of an audio output: whole-percent level and mute state.</summary>
public readonly record struct SoundReading(int Volume, bool Muted)
{
    public VolumeStep Step => SoundLevels.Step(Volume, Muted);
}

/// <summary>A background read the sound tile should start: wait <see cref="Delay"/>, then read.</summary>
public readonly record struct SoundReadRequest(int Ticket, TimeSpan Delay);

/// <summary>
/// Schedules the sound tile's background reads of the default output and keeps the last
/// reading. Reads never overlap, the first scheduled tick only starts a delayed read, and a
/// reading reported by the open panel supersedes a read that was already in flight.
/// </summary>
public sealed class SoundTileReadings
{
    /// <summary>Delay before the first read, so the tile's first tick does no audio work.</summary>
    public static readonly TimeSpan FirstReadDelay = TimeSpan.FromSeconds(1);

    int version;
    bool reading;
    bool started;

    /// <summary>Whether any reading (or the absence of an output) has been recorded.</summary>
    public bool Known { get; private set; }

    /// <summary>The last reading; null when unknown or when no output was available.</summary>
    public SoundReading? Current { get; private set; }

    /// <summary>
    /// Called on each scheduled tile tick. Returns the read to start, or null while a read is
    /// still in flight.
    /// </summary>
    public SoundReadRequest? Tick()
    {
        if (reading)
            return null;
        reading = true;
        var delay = started ? TimeSpan.Zero : FirstReadDelay;
        started = true;
        return new SoundReadRequest(version, delay);
    }

    /// <summary>
    /// Records the result of a background read. <paramref name="completed"/> is false when the
    /// read was cancelled or failed unexpectedly; the schedule is released either way. Returns
    /// whether the shown state changed.
    /// </summary>
    public bool Complete(int ticket, SoundReading? value, bool completed = true)
    {
        reading = false;
        return completed && ticket == version && Set(value);
    }

    /// <summary>
    /// Records a reading the panel already has after a user change; an in-flight read started
    /// before it is discarded. Returns whether the shown state changed.
    /// </summary>
    public bool Report(SoundReading value)
    {
        version++;
        return Set(value);
    }

    /// <summary>The next activation starts again with a delayed first read.</summary>
    public void Restart() => started = false;

    bool Set(SoundReading? value)
    {
        if (Known && Current == value)
            return false;
        Known = true;
        Current = value;
        return true;
    }
}
