namespace Brisa.Core;

public sealed record FolderEntry(string Name, string Path, bool Directory);

public sealed record FolderListing(string Path, IReadOnlyList<FolderEntry> Entries, bool Truncated);

/// <summary>One item as the file system reports it, before filtering and ordering.</summary>
public readonly record struct FolderItem(string Name, string Path, FileAttributes Attributes);

public static class FolderBrowser
{
    /// <summary>How many items are read at most before choosing what to show.</summary>
    public const int ScanLimit = 5000;

    public static FolderListing Read(string path, int limit = 200)
    {
        if (limit is < 1 or > 500)
            throw new ArgumentOutOfRangeException(nameof(limit));
        var directory = new DirectoryInfo(path);
        var items = directory
            .EnumerateFileSystemInfos()
            .Take(ScanLimit + 1)
            .Select(item => new FolderItem(item.Name, item.FullName, item.Attributes))
            .ToArray();
        var (entries, truncated) = Arrange(items, limit);
        return new(directory.FullName, entries, truncated);
    }

    /// <summary>
    /// What the quick view shows: hidden and system items left out (as in Explorer by default),
    /// folders first and then by name, at most <paramref name="limit"/>. Ordering happens
    /// before the cut, so the first folders and names are shown, not whatever the file system
    /// returned first. Truncated when more items qualify or the scan stopped at
    /// <paramref name="scanLimit"/>.
    /// </summary>
    public static (IReadOnlyList<FolderEntry> Entries, bool Truncated) Arrange(
        IReadOnlyList<FolderItem> items,
        int limit,
        int scanLimit = ScanLimit
    )
    {
        var visible = items
            .Take(scanLimit)
            .Where(item => (item.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
            .Select(item => new FolderEntry(
                item.Name,
                item.Path,
                (item.Attributes & FileAttributes.Directory) != 0
            ))
            .OrderByDescending(item => item.Directory)
            .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToArray();
        return (visible.Take(limit).ToArray(), visible.Length > limit || items.Count > scanLimit);
    }
}
