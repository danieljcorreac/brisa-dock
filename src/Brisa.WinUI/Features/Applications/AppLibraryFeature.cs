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

    public void SearchInstalledApps(string query)
    {
        installedSearch = query;
        installedSource = 0;
        ShowInstalledApps();
    }
}
