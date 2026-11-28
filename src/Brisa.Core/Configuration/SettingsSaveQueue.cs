namespace Brisa.Core;

public sealed class SettingsSaveQueue : IDisposable
{
    readonly object gate = new();
    readonly object writer = new();
    readonly SettingsStore store;
    readonly Action<Exception> onFailure;
    readonly TimeSpan delay;
    readonly Timer timer;
    SettingsStore.Snapshot? pending;
    long queuedAt;
    bool disposed;

    public SettingsSaveQueue(
        SettingsStore store,
        Action<Exception> onFailure,
        TimeSpan? delay = null
    )
    {
        this.store = store;
        this.onFailure = onFailure;
        this.delay = delay ?? TimeSpan.FromMilliseconds(500);
        timer = new(_ => WriteDue());
    }

    public void Queue(DockSettings settings)
    {
        var snapshot = SettingsStore.Serialize(settings);
        lock (gate)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            pending = snapshot;
            queuedAt = System.Diagnostics.Stopwatch.GetTimestamp();
            timer.Change(delay, Timeout.InfiniteTimeSpan);
        }
    }

    void WriteDue()
    {
        Exception? failure = null;
        lock (writer)
        {
            lock (gate)
            {
                if (disposed || pending == null)
                    return;
                var remaining = delay - System.Diagnostics.Stopwatch.GetElapsedTime(queuedAt);
                if (remaining > TimeSpan.Zero)
                {
                    timer.Change(remaining, Timeout.InfiniteTimeSpan);
                    return;
                }
            }
            try
            {
                WritePending();
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                failure = error;
            }
        }
        if (failure != null)
            onFailure(failure);
    }

    void WritePending()
    {
        SettingsStore.Snapshot? snapshot;
        lock (gate)
            snapshot = pending;
        if (snapshot == null)
            return;
        store.SaveSerialized(snapshot);
        lock (gate)
            if (ReferenceEquals(pending, snapshot))
                pending = null;
    }

    public void Flush()
    {
        lock (writer)
        {
            lock (gate)
            {
                ObjectDisposedException.ThrowIf(disposed, this);
                timer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
            }
            WritePending();
        }
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            timer.Dispose();
        }
    }
}
