namespace Brisa.Core;

public sealed class ClaudeCacheWatcher : IDisposable
{
    readonly FileSystemWatcher watcher;
    long version;
    Exception? failure;

    public ClaudeCacheWatcher(string directory)
    {
        watcher = new FileSystemWatcher(directory, ClaudeFileProvider.CacheFileName)
        {
            NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
        };
        watcher.Changed += Changed;
        watcher.Created += Changed;
        watcher.Deleted += Changed;
        watcher.Renamed += Changed;
        watcher.Error += (_, e) => Interlocked.Exchange(ref failure, e.GetException());
        try
        {
            watcher.EnableRaisingEvents = true;
        }
        catch
        {
            // Release the native watcher if activation fails, then propagate the error.
            watcher.Dispose();
            throw;
        }
    }

    void Changed(object sender, FileSystemEventArgs args) => Interlocked.Increment(ref version);

    public long Version => Interlocked.Read(ref version);

    public Exception? Failure => Volatile.Read(ref failure);

    public void Dispose() => watcher.Dispose();
}
