using Brisa.Core;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed partial class AppLibraryFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockWork work,
    IDockWindow windowServices,
    Action ShowAppsManager,
    Func<Grid, string, double?, Task> LoadIconAsync,
    Func<IReadOnlyList<RunningApp>> getRunningApps,
    Action<string> bringIntoView,
    Func<Task> AddAppAsync,
    Action<RunningApp, string?> ShowAppWindows
)
{
    DockSettings settings => preferences.Settings;
    public bool PickingShortcut
    {
        get => pickingShortcut;
        set => pickingShortcut = value;
    }
    public string ShortcutFeedback => shortcutFeedback;

    Action? undoShortcutChange;
    bool feedbackFresh;

    /// <summary>True once after a change, so the manager can move focus to its "Deshacer".</summary>
    public bool TakeFreshFeedback()
    {
        bool fresh = feedbackFresh;
        feedbackFresh = false;
        return fresh;
    }

    /// <summary>Whether the last unpin or ungroup can still be undone from the manager.</summary>
    public bool CanUndoShortcutChange => undoShortcutChange != null;

    /// <summary>
    /// Remembers the pinned shortcuts, groups and order before an unpin or ungroup, so the
    /// manager can offer "Deshacer" instead of asking for confirmation first.
    /// </summary>
    public void RememberShortcutState()
    {
        var apps = settings.Apps.ToList();
        var groups = settings.AppGroups.Select(g => g with { AppIds = g.AppIds.ToList() }).ToList();
        var order = settings.PinnedOrder.ToList();
        feedbackFresh = true;
        undoShortcutChange = () =>
        {
            settings.Apps = apps;
            settings.AppGroups = groups;
            settings.PinnedOrder = order;
        };
    }

    /// <summary>Records what changed for the manager's feedback line.</summary>
    public void ReportShortcutChange(string feedback, bool undoable)
    {
        shortcutFeedback = feedback;
        if (!undoable)
            undoShortcutChange = null;
    }

    public void UndoShortcutChange()
    {
        var undo = undoShortcutChange;
        undoShortcutChange = null;
        if (undo == null)
            return;
        undo();
        shortcutFeedback = "Se ha deshecho el cambio.";
        preferences.Save();
        work.RebuildDock();
        ShowAppsManager();
    }

    public void SearchInstalledApps(string query)
    {
        installedSearch = query;
        installedSource = 0;
        ShowInstalledApps();
    }
}
