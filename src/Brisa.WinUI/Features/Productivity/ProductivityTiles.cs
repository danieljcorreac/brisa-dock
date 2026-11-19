using Brisa.Core;
using Microsoft.UI.Xaml;
using static Brisa.WinUI.MetricTiles;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    (FrameworkElement, Action?) BuildTimerTile(Action open) =>
        BuildMetricTile(
            this,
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
            this,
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
            this,
            Definition(WidgetIds.Focus),
            open,
            MetricShape.CaptionSpacing,
            (value, caption, _, _, _, _) =>
            {
                value.Text = FormatFocus();
                caption.Text = focusSession.Phase == FocusPhase.Work ? "FOCO" : "DESCANSO";
            }
        );
}
