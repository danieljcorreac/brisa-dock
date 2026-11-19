using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    FocusSession focusSession = new(new());
    TextBlock? focusCounter;
    ProgressRing? focusRing;
    DateTimeOffset lastSessionCheckpoint;
    bool QuietNow =>
        AlertPolicy.IsQuiet(
            DateTime.Now,
            settings.QuietHours,
            settings.QuietStart,
            settings.QuietEnd
        );
    string FocusLabel =>
        focusSession.Phase switch
        {
            FocusPhase.ShortBreak => "Descanso corto",
            FocusPhase.LongBreak => "Descanso largo",
            _ => "Concentraci\u00f3n",
        };

    string FormatFocus() => DurationText(focusSession.Remaining(DateTimeOffset.Now));

    void TickProductivity()
    {
        var now = DateTimeOffset.Now;
        if (focusSession.Tick(now))
        {
            SaveSessionState();
            if (!QuietNow)
            {
                windowsIntegration?.Notify(
                    "Foco",
                    FocusLabel + " \u00b7 " + focusSession.Duration.TotalMinutes + " min"
                );
                if (settings.TimerSound)
                    DesktopUtilities.TimerAlert();
            }
            if (panel?.PageId == PageIds.Focus && panel.AppWindow.IsVisible)
                ShowFocus();
        }
        if (panel?.PageId == PageIds.Focus && panel.AppWindow.IsVisible)
        {
            if (focusCounter != null)
                focusCounter.Text = FormatFocus();
            if (focusRing != null)
                focusRing.Value = Math.Clamp(
                    100
                        - focusSession.Remaining(now).TotalSeconds
                            / focusSession.Duration.TotalSeconds
                            * 100,
                    0,
                    100
                );
        }
        if (
            (focusSession.Running || countdown.Running)
            && now - lastSessionCheckpoint >= TimeSpan.FromSeconds(30)
        )
        {
            lastSessionCheckpoint = now;
            SaveSessionState();
        }
    }

    void SaveSessionState() => SaveSessionState(flush: false);

    void FlushSessionState() => SaveSessionState(flush: true);

    void SaveSessionState(bool flush, bool propagateFailure = false)
    {
        lastSessionCheckpoint = DateTimeOffset.Now;
        settings.FocusState = focusSession.Snapshot(DateTimeOffset.Now);
        settings.TimerRemainingSeconds = countdown.Remaining(DateTimeOffset.Now).TotalSeconds;
        try
        {
            saves.Queue(settings);
            if (flush || closing)
                saves.Flush();
        }
        catch (Exception e)
            when (!propagateFailure && e is (System.IO.IOException or UnauthorizedAccessException))
        {
            if (!closing)
                ReportSaveFailure();
        }
    }

    void ShowFocus()
    {
        var body = Ui.Stack(14);
        var face = new Grid
        {
            Width = 190,
            Height = 190,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        face.Children.Add(
            new Microsoft.UI.Xaml.Shapes.Ellipse
            {
                Width = 186,
                Height = 186,
                Stroke = Ui.Brush(Ui.Light ? "#467C6C" : "#B9E9D6"),
                StrokeThickness = 4,
                Opacity = .16,
            }
        );
        focusRing = new ProgressRing
        {
            Width = 186,
            Height = 186,
            IsIndeterminate = false,
            Value = 0,
            Foreground = Ui.Brush(Ui.Light ? "#477F6E" : "#B9E9D6"),
        };
        face.Children.Add(focusRing);
        var inside = Ui.Stack(3);
        inside.HorizontalAlignment = HorizontalAlignment.Center;
        inside.VerticalAlignment = VerticalAlignment.Center;
        focusCounter = Ui.Text(FormatFocus(), 38, bold: true);
        focusCounter.HorizontalAlignment = HorizontalAlignment.Center;
        inside.Children.Add(focusCounter);
        inside.Children.Add(Ui.Text(FocusLabel, 11, Ui.MutedColor));
        face.Children.Add(inside);
        body.Children.Add(face);
        body.Children.Add(
            Ui.Text(
                $"{focusSession.Completed} sesiones completadas \u00b7 descanso largo cada {focusSession.Options.Rounds}",
                12,
                Ui.MutedColor
            )
        );
        body.Children.Add(
            Ui.Button(
                focusSession.Running ? "Pausar" : "Empezar",
                "Iniciar o pausar foco",
                () =>
                {
                    focusSession.Toggle(DateTimeOffset.Now);
                    SaveSessionState();
                    ShowFocus();
                },
                true
            )
        );
        body.Children.Add(Ui.Button("Reiniciar ciclo", "Reiniciar ciclo de foco", () =>
            {
                focusSession.Reset();
                SaveSessionState();
                ShowFocus();
            }));
        var work = new NumberBox
        {
            Header = "Concentraci\u00f3n (min)",
            Value = settings.Focus.WorkMinutes,
            Minimum = 1,
            Maximum = 180,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        var shortBreak = new NumberBox
        {
            Header = "Descanso corto (min)",
            Value = settings.Focus.ShortBreakMinutes,
            Minimum = 1,
            Maximum = 60,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        var longBreak = new NumberBox
        {
            Header = "Descanso largo (min)",
            Value = settings.Focus.LongBreakMinutes,
            Minimum = 1,
            Maximum = 120,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        var rounds = new NumberBox
        {
            Header = "Sesiones entre descansos largos",
            Value = settings.Focus.Rounds,
            Minimum = 1,
            Maximum = 12,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        var automatic = new ToggleSwitch
        {
            Header = "Continuar autom\u00e1ticamente",
            IsOn = settings.Focus.AutoAdvance,
        };
        var options = Ui.Stack(10);
        options.Children.Add(work);
        options.Children.Add(shortBreak);
        options.Children.Add(longBreak);
        options.Children.Add(rounds);
        options.Children.Add(automatic);
        options.Children.Add(
            Ui.Button("Aplicar y reiniciar ciclo", "Aplicar configuraci\u00f3n de foco", () =>
            {
                int Number(double value, int fallback) =>
                    double.IsFinite(value) ? (int)value : fallback;
                settings.Focus = new FocusOptions(
                    Number(work.Value, 25),
                    Number(shortBreak.Value, 5),
                    Number(longBreak.Value, 15),
                    Number(rounds.Value, 4),
                    automatic.IsOn
                ).Normalize();
                focusSession.Configure(settings.Focus);
                SaveSessionState();
                ShowFocus();
            })
        );
        body.Children.Add(
            new Expander
            {
                Header = "Duraciones y rondas",
                Content = options,
                HorizontalAlignment = HorizontalAlignment.Stretch,
            }
        );
        body.Children.Add(
            Ui.Text(
                "Al cerrar Brisa se conserva el tiempo restante. Al volver, el ciclo queda en pausa para que lo retomes.",
                11,
                Ui.MutedColor
            )
        );
        ShowPage(PageIds.Focus, "Tiempo para ti", "FOCO \u00b7 DESCANSOS \u00b7 RONDAS", body);
        TickProductivity();
    }
}
