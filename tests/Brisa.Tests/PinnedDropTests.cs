using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class PinnedDropTests
{
    [Fact]
    public void Dropping_on_a_group_adds_to_it() =>
        Assert.Equal(PinnedDropAction.AddToGroup, PinnedDrop.Decide("mail", null, "work"));

    [Fact]
    public void Dropping_on_another_shortcut_creates_a_group() =>
        Assert.Equal(PinnedDropAction.CreateGroup, PinnedDrop.Decide("mail", "notes", null));

    [Fact]
    public void Dropping_on_itself_does_nothing() =>
        Assert.Equal(PinnedDropAction.None, PinnedDrop.Decide("mail", "mail", null));

    [Fact]
    public void Dropping_outside_any_target_does_nothing() =>
        Assert.Equal(PinnedDropAction.None, PinnedDrop.Decide("mail", null, null));
}
