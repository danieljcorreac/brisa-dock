using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class FolderBrowserTests
{
    static FolderItem File(string name, FileAttributes attributes = FileAttributes.Normal) =>
        new(name, @"X:\" + name, attributes);

    static FolderItem Folder(string name) => new(name, @"X:\" + name, FileAttributes.Directory);

    [Fact]
    public void Folders_come_first_then_names()
    {
        var (entries, _) = FolderBrowser.Arrange(
            [File("b.txt"), Folder("Zeta"), File("a.txt"), Folder("alfa")],
            10
        );
        Assert.Equal(["alfa", "Zeta", "a.txt", "b.txt"], entries.Select(e => e.Name));
    }

    [Fact]
    public void Ordering_happens_before_the_limit()
    {
        var (entries, _) = FolderBrowser.Arrange([File("c"), File("b"), Folder("z"), File("a")], 2);
        Assert.Equal(["z", "a"], entries.Select(e => e.Name));
    }

    [Fact]
    public void Hidden_and_system_items_are_left_out()
    {
        var (entries, _) = FolderBrowser.Arrange(
            [
                File("desktop.ini", FileAttributes.Hidden | FileAttributes.System),
                File(".git", FileAttributes.Hidden),
                File("thumbs", FileAttributes.System),
                File("notes.txt"),
            ],
            10
        );
        Assert.Equal(["notes.txt"], entries.Select(e => e.Name));
    }

    [Fact]
    public void Hidden_items_do_not_count_toward_truncation()
    {
        var (_, truncated) = FolderBrowser.Arrange(
            [File("a"), File("b"), File(".hidden", FileAttributes.Hidden)],
            2
        );
        Assert.False(truncated);
    }

    [Fact]
    public void More_visible_items_than_the_limit_are_truncated()
    {
        var (_, truncated) = FolderBrowser.Arrange([File("a"), File("b"), File("c")], 2);
        Assert.True(truncated);
    }

    [Fact]
    public void A_scan_that_stopped_early_is_truncated()
    {
        var (entries, truncated) = FolderBrowser.Arrange(
            [File("a"), File("b"), File("c")],
            10,
            scanLimit: 2
        );
        Assert.True(truncated && entries.Count == 2);
    }
}
