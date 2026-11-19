using Brisa.Core;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed partial class AppLibraryFeature(
    IDockHost host,
    Action ShowAppsManager,
    Func<Grid, string, double?, Task> LoadIconAsync,
    Func<IReadOnlyList<RunningApp>> getRunningApps,
    Action<string> bringIntoView,
    Action AddApp,
    Action<RunningApp, string?> ShowAppWindows
)
{
    DockSettings settings => host.Settings;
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
