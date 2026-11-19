using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    (FrameworkElement, Action?) BuildTimerTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Timer),
            open,
            MetricShape.Plain,
            (value, caption, _, _, _, _) =>
            {
                value.Text = timerFinished
                    ? "Listo ✓"
                    : DurationText(countdown.Remaining(DateTimeOffset.Now));
                caption.Text = countdown.Running ? "EN MARCHA" : "TEMPORIZADOR";
            }
        );

    (FrameworkElement, Action?) BuildStopwatchTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Stopwatch),
            open,
            MetricShape.Plain,
            (value, caption, _, _, _, _) =>
            {
                value.Text = DurationText(chronometer.Elapsed);
                caption.Text = chronometer.IsRunning ? "CRONOMETRANDO" : "CRONÓMETRO";
            }
        );

    (FrameworkElement, Action?) BuildFocusTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Focus),
            open,
            MetricShape.CaptionSpacing,
            (value, caption, _, _, _, _) =>
            {
                value.Text = FormatFocus();
                caption.Text = focusSession.Phase == FocusPhase.Work ? "FOCO" : "DESCANSO";
            }
        );

    (FrameworkElement, Action?) BuildTasksTile(Action open) =>
        BuildMetricTile(
            Definition(WidgetIds.Tasks),
            open,
            MetricShape.Tasks,
            (value, _, progress, _, _, _) =>
            {
                int total = settings.Tasks.Count(t => !t.Archived);
                int done = settings.Tasks.Count(t => !t.Archived && t.Done);
                value.Text = total == 0 ? "0" : $"{done}/{total}";
                progress!.Set(
                    total == 0 ? 0 : done * 100d / total,
                    Ui.Light ? "#467C6C" : "#B8E5D4"
                );
                progress.Visibility = total == 0 ? Visibility.Collapsed : Visibility.Visible;
            }
        );
}
