using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal interface IDockSettings
{
    DockSettings Settings { get; }
    void Save();
}

internal interface IDockPanels
{
    /// <summary>
    /// Shows a panel page. When the page is newly opened, <paramref name="initialFocus"/> (if
    /// given and focusable) receives programmatic focus after layout, so the keyboard focus
    /// visual appears when the panel was opened from the keyboard; otherwise the close button
    /// is focused as before.
    /// </summary>
    void ShowPage(
        string id,
        string title,
        string description,
        UIElement body,
        bool wide = false,
        Control? initialFocus = null
    );
    void ShowLivePage(LiveDockPage page);
    void RefreshLivePage(string id);
    bool IsPageVisible(string id);
    void ShowMessage(string title, string message);
    void SetLivePanelUpdate(Action? update);

    /// <summary>Vertical scroll offset of the visible page, or null when no panel is shown.</summary>
    double? PageScrollOffset { get; }

    /// <summary>
    /// Restores a saved scroll offset on page <paramref name="id"/> after its layout settles, then
    /// runs <paramref name="settled"/>. Used when returning to a page that had to be rebuilt.
    /// Panel position and size are not affected.
    /// </summary>
    void RestorePageScroll(string id, double offset, Action? settled = null);
}

internal interface IDockNotifications
{
    bool Notify(string title, string message);
    bool QuietNow { get; }
    bool TrayActive { get; }
}

internal interface IDockWork
{
    void RebuildDock();

    /// <summary>Runs the whole dock tick now: every tile, live panel and periodic callback.</summary>
    void Refresh();

    /// <summary>
    /// Refreshes only widget <paramref name="id"/>'s tile now, if it is on the dock. Prefer it
    /// when a feature changed data that only its own tile shows.
    /// </summary>
    void RefreshWidget(string id);
    bool IsWidgetActive(string id);
    void RunBackground(string key, Func<CancellationToken, Task> work);
    CancellationToken Lifetime { get; }
    bool Closing { get; }
}

internal interface IDockWindow
{
    /// <summary>Opens an address, Windows page, folder or file; says so in a message if it fails.</summary>
    void Launch(string target);

    /// <summary>Opens <paramref name="target"/> without a message; false when Windows refused.</summary>
    bool TryLaunch(string target);
    nint WindowHandle { get; }
    Task<T?> PickForPanel<T>(object picker, Func<Windows.Foundation.IAsyncOperation<T>> choose)
        where T : class;
}

internal interface IDockTiles
{
    Button Tile(UIElement content, string name, Action action, double width);
}
