namespace Brisa.Core;

public enum PinnedDropAction
{
    /// <summary>Nothing happens: no target, or the pinned shortcut itself.</summary>
    None,

    /// <summary>The dragged shortcut joins the group under the pointer.</summary>
    AddToGroup,

    /// <summary>The dragged shortcut and the one under the pointer start a new group.</summary>
    CreateGroup,
}

/// <summary>
/// What dropping a dragged pinned shortcut on a dock tile does. The dock highlights the target
/// and shows the matching hint while dragging, and applies the same decision on release.
/// </summary>
public static class PinnedDrop
{
    public static PinnedDropAction Decide(string source, string? targetApp, string? targetGroup) =>
        targetGroup != null ? PinnedDropAction.AddToGroup
        : targetApp != null && targetApp != source ? PinnedDropAction.CreateGroup
        : PinnedDropAction.None;
}
