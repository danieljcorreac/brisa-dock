using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

/// <summary>
/// A panel is sized when its page is shown. For live pages whose content grows or shrinks in
/// place (a list gaining rows, a form opening), this shows the same page again once the content
/// height has settled, so the panel height follows. The content is not rebuilt and the panel
/// keeps its anchor.
/// </summary>
internal static class LivePageLayout
{
    public static void FollowHeight(
        IDockPanels panels,
        LiveDockPage page,
        FrameworkElement body,
        Action? reshown = null
    )
    {
        // Top alignment keeps the measured height equal to the content, so shrinking shows too.
        body.VerticalAlignment = VerticalAlignment.Top;
        var settle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        settle.Tick += (_, _) =>
        {
            settle.Stop();
            if (!panels.IsPageVisible(page.Id) || !body.IsLoaded)
                return;
            panels.ShowLivePage(page);
            reshown?.Invoke();
        };
        body.SizeChanged += (_, e) =>
        {
            if (
                e.PreviousSize.Height == 0
                || Math.Abs(e.NewSize.Height - e.PreviousSize.Height) < 1
            )
                return;
            settle.Stop();
            settle.Start();
        };
        body.Unloaded += (_, _) => settle.Stop();
    }
}
