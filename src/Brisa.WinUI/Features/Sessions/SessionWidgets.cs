using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal sealed class FocusWidget(SessionFeature sessions) : UpdatingWidget(WidgetIds.Focus)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        sessions.BuildFocusTile(openPanel);

    public override void OpenPanel() => sessions.ShowFocus();
}

internal sealed class TimerWidget(SessionFeature sessions) : UpdatingWidget(WidgetIds.Timer)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        sessions.BuildTimerTile(openPanel);

    public override void OpenPanel() => sessions.ShowTimer();
}

internal sealed class StopwatchWidget(SessionFeature sessions) : UpdatingWidget(WidgetIds.Stopwatch)
{
    protected override (FrameworkElement, Action?) CreateTile(Action openPanel) =>
        sessions.BuildStopwatchTile(openPanel);

    public override void OpenPanel() => sessions.ShowStopwatch();
}
