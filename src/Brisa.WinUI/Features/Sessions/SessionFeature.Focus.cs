using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed partial class SessionFeature
{
    FocusSession focusSession = new(new());

    // Set when a phase ends by itself, so an open panel pulses once for it.
    bool focusPhaseCompleted;

    string FocusLabel =>
        focusSession.Phase switch
        {
            FocusPhase.ShortBreak => "Descanso corto",
            FocusPhase.LongBreak => "Descanso largo",
            _ => "Concentración",
        };

    string FocusInk =>
        focusSession.Phase == FocusPhase.Work ? Ui.Palette.FocusRing : Ui.Palette.FocusBreakRing;

    string FormatFocus() => DurationText(focusSession.Remaining(time.GetLocalNow()));

    void TickProductivity()
    {
        var now = time.GetLocalNow();
        if (focusSession.Tick(now))
        {
            focusPhaseCompleted = true;
            SaveSessionState();
            work.RefreshWidget(WidgetIds.Focus);
            if (!notifications.QuietNow)
            {
                var (title, message) = FocusPhaseNotice();
                notifications.Notify(title, message);
                if (settings.TimerSound)
                    DesktopUtilities.TimerAlert();
            }
        }
        if (checkpoints.IsDue(focusSession, countdown, now))
            SaveSessionState();
    }

    /// <summary>What just ended and what comes next, saying when the next phase waits.</summary>
    (string Title, string Message) FocusPhaseNotice()
    {
        int minutes = (int)focusSession.Duration.TotalMinutes;
        bool waits = !focusSession.Running;
        return focusSession.Phase switch
        {
            FocusPhase.ShortBreak => (
                "Sesión terminada",
                $"Toca descansar {minutes} min."
                    + (waits ? " Empieza el descanso cuando quieras." : "")
            ),
            FocusPhase.LongBreak => (
                "Sesión terminada",
                $"Toca un descanso largo de {minutes} min."
                    + (waits ? " Empieza el descanso cuando quieras." : "")
            ),
            _ => (
                "Descanso terminado",
                $"Empieza a concentrarte ({minutes} min)."
                    + (waits ? " Pulsa Empezar cuando quieras." : "")
            ),
        };
    }

    string FocusRoundText =>
        focusSession.Phase == FocusPhase.Work
            ? $"Ronda {focusSession.Round} de {focusSession.Options.Rounds}"
        : focusSession.Phase == FocusPhase.LongBreak ? "Fin del ciclo"
        : $"Después, ronda {focusSession.Round % focusSession.Options.Rounds + 1}";

    /// <summary>Focus state, without the per-second value, for the tile caption and help text.</summary>
    (string Caption, string Description) FocusReading(DateTimeOffset now)
    {
        string phase =
            FocusLabel
            + (
                focusSession.Phase == FocusPhase.Work
                    ? $", ronda {focusSession.Round} de {focusSession.Options.Rounds}"
                    : ""
            );
        var remaining = focusSession.Remaining(now);
        if (focusSession.Running)
            return (
                focusSession.Phase == FocusPhase.Work
                    ? $"FOCO {focusSession.Round}/{focusSession.Options.Rounds}"
                    : "DESCANSO",
                phase
                    + ", en marcha, termina a las "
                    + ClockFormat.Time(now + remaining, settings.Clock12Hour, seconds: false)
            );
        return remaining < focusSession.Duration
            ? ("EN PAUSA", phase + ", en pausa, quedan " + DurationText(remaining))
            : (
                focusSession.Phase == FocusPhase.Work ? "FOCO" : "DESCANSO",
                phase + ", lista para empezar"
            );
    }

    public void ShowFocus()
    {
        focusPhaseCompleted = false;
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
                Stroke = Ui.MeterTrack(Ui.Palette.ProductivityProgress),
                StrokeThickness = 4,
                Opacity = Ui.HighContrast ? 1 : .16,
            }
        );
        var focusRing = new ProgressRing
        {
            Width = 186,
            Height = 186,
            IsIndeterminate = false,
            Value = 0,
            Foreground = Ui.MeterInk(FocusInk),
        };
        face.Children.Add(focusRing);
        var inside = Ui.Stack(2);
        inside.HorizontalAlignment = HorizontalAlignment.Center;
        inside.VerticalAlignment = VerticalAlignment.Center;
        var focusCounter = Ui.Text(FormatFocus(), 38, bold: true);
        focusCounter.HorizontalAlignment = HorizontalAlignment.Center;
        inside.Children.Add(focusCounter);
        var phase = Ui.Text(FocusLabel, 14, Ui.TextColor, bold: true);
        phase.HorizontalAlignment = HorizontalAlignment.Center;
        inside.Children.Add(phase);
        var round = Ui.Text(FocusRoundText, 11, Ui.MutedColor);
        round.HorizontalAlignment = HorizontalAlignment.Center;
        inside.Children.Add(round);
        face.Children.Add(inside);
        body.Children.Add(face);
        var summary = Ui.Text("", 12, Ui.MutedColor);
        summary.HorizontalAlignment = HorizontalAlignment.Center;
        body.Children.Add(summary);
        Action? update = null;
        var controls = new Grid { ColumnSpacing = 8 };
        controls.ColumnDefinitions.Add(new());
        controls.ColumnDefinitions.Add(new());
        var toggle = Ui.Button(
            "Empezar",
            "Empezar foco",
            () =>
            {
                focusSession.Toggle(time.GetLocalNow());
                SaveSessionState();
                work.RefreshWidget(WidgetIds.Focus);
                update?.Invoke();
            },
            true
        );
        // The visible label names the action; a fixed tooltip would go stale.
        ToolTipService.SetToolTip(toggle, null);
        controls.Children.Add(toggle);
        var skip = Ui.Button("Saltar fase", "Saltar a la siguiente fase", () =>
        {
            focusSession.Skip(time.GetLocalNow());
            SaveSessionState();
            work.RefreshWidget(WidgetIds.Focus);
            update?.Invoke();
        });
        Grid.SetColumn(skip, 1);
        controls.Children.Add(skip);
        body.Children.Add(controls);

        // Resetting loses completed sessions and time spent: confirm inline when there is any.
        Button reset = null!,
            cancelReset = null!;
        Border confirmReset = null!;
        void ResetCycle()
        {
            focusSession.Reset();
            SaveSessionState();
            work.RefreshWidget(WidgetIds.Focus);
            confirmReset.Visibility = Visibility.Collapsed;
            update?.Invoke();
            Ui.FocusSoon(toggle);
        }
        reset = Ui.Button("Reiniciar ciclo", "Reiniciar ciclo de foco", () =>
        {
            if (!focusSession.HasProgress(time.GetLocalNow()))
                return;
            confirmReset.Visibility = Visibility.Visible;
            Ui.FocusSoon(cancelReset);
        });
        body.Children.Add(reset);
        var confirm = Ui.Stack(8);
        var confirmText = Ui.Text("", 12, Ui.TextColor);
        confirm.Children.Add(confirmText);
        var confirmButtons = new Grid { ColumnSpacing = 8 };
        confirmButtons.ColumnDefinitions.Add(new());
        confirmButtons.ColumnDefinitions.Add(new());
        confirmButtons.Children.Add(
            Ui.Button("Reiniciar", "Confirmar reiniciar ciclo", ResetCycle)
        );
        cancelReset = Ui.Button("Cancelar", "Cancelar reiniciar ciclo", () =>
        {
            confirmReset.Visibility = Visibility.Collapsed;
            Ui.FocusSoon(reset);
        });
        Grid.SetColumn(cancelReset, 1);
        confirmButtons.Children.Add(cancelReset);
        confirm.Children.Add(confirmButtons);
        confirmReset = Ui.Card(confirm, 12);
        confirmReset.Visibility = Visibility.Collapsed;
        body.Children.Add(confirmReset);

        var workMinutes = new NumberBox
        {
            Header = "Concentración (min)",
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
            Header = "Continuar automáticamente",
            IsOn = settings.Focus.AutoAdvance,
        };
        var options = Ui.Stack(10);
        options.Children.Add(workMinutes);
        options.Children.Add(shortBreak);
        options.Children.Add(longBreak);
        options.Children.Add(rounds);
        options.Children.Add(automatic);
        options.Children.Add(Ui.Button("Aplicar duraciones", "Aplicar configuración de foco", () =>
            {
                int Number(double value, int fallback) =>
                    double.IsFinite(value) ? (int)value : fallback;
                settings.Focus = new FocusOptions(
                    Number(workMinutes.Value, 25),
                    Number(shortBreak.Value, 5),
                    Number(longBreak.Value, 15),
                    Number(rounds.Value, 4),
                    automatic.IsOn
                ).Normalize();
                // Keeps the phase, the completed sessions and the time already spent.
                focusSession.Reconfigure(settings.Focus, time.GetLocalNow());
                SaveSessionState();
                work.RefreshWidget(WidgetIds.Focus);
                workMinutes.Value = settings.Focus.WorkMinutes;
                shortBreak.Value = settings.Focus.ShortBreakMinutes;
                longBreak.Value = settings.Focus.LongBreakMinutes;
                rounds.Value = settings.Focus.Rounds;
                update?.Invoke();
            }));
        var sound = new ToggleSwitch
        {
            Header = "Sonido al terminar cada fase",
            IsOn = settings.TimerSound,
        };
        sound.Toggled += (_, _) =>
        {
            if (settings.TimerSound == sound.IsOn)
                return;
            settings.TimerSound = sound.IsOn;
            preferences.Save();
        };
        options.Children.Add(sound);
        options.Children.Add(
            Ui.Text("El sonido se comparte con el temporizador.", 11, Ui.MutedColor)
        );
        body.Children.Add(
            new Expander
            {
                Header = "Duraciones, rondas y sonido",
                Content = options,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }
        );
        body.Children.Add(
            Ui.Text(
                "Al terminar cada fase avisa con una notificación; las horas silenciosas la silencian. Al cerrar Brisa se conserva el tiempo restante y, al volver, el ciclo queda en pausa para que lo retomes.",
                11,
                Ui.MutedColor
            )
        );

        FocusPhase? shownPhase = null;
        Storyboard? ringMotion = null;
        void Update()
        {
            var now = time.GetLocalNow();
            SetText(focusCounter, FormatFocus());
            double progress = Math.Clamp(
                100 - focusSession.Remaining(now) / focusSession.Duration * 100,
                0,
                100
            );
            bool phaseChanged = shownPhase != null && shownPhase != focusSession.Phase;
            if (shownPhase != focusSession.Phase)
            {
                shownPhase = focusSession.Phase;
                SetText(phase, FocusLabel);
                focusRing.Foreground = Ui.MeterInk(FocusInk);
            }
            SetText(round, FocusRoundText);
            if (phaseChanged && !Ui.ReducedMotion && focusRing.IsLoaded)
            {
                // Phase change: fade the label and ring colour in, ease the ring to its new
                // value, and pulse once when the phase ended by itself.
                Ui.Crossfade(phase, 150);
                Ui.Crossfade(focusRing, 150);
                ringMotion?.Stop();
                var ease = new DoubleAnimation
                {
                    From = focusRing.Value,
                    To = progress,
                    Duration = new Duration(TimeSpan.FromMilliseconds(220)),
                    EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut },
                    EnableDependentAnimation = true,
                };
                Storyboard.SetTarget(ease, focusRing);
                Storyboard.SetTargetProperty(ease, "Value");
                var motion = new Storyboard();
                motion.Children.Add(ease);
                // The base value is already the target; stopping hands control back to it.
                motion.Completed += (_, _) => motion.Stop();
                focusRing.Value = progress;
                ringMotion = motion;
                motion.Begin();
                if (focusPhaseCompleted)
                    Ui.Pulse(face);
            }
            else if (focusRing.Value != progress)
                focusRing.Value = progress;
            focusPhaseCompleted = false;
            string status =
                (
                    focusSession.Completed == 1
                        ? "1 sesión completada"
                        : $"{focusSession.Completed} sesiones completadas"
                ) + $" · descanso largo cada {focusSession.Options.Rounds}";
            SetText(summary, status);
            string action =
                focusSession.Running ? "Pausar"
                : focusSession.Remaining(now) < focusSession.Duration ? "Continuar"
                : focusSession.Phase == FocusPhase.Work ? "Empezar"
                : "Empezar descanso";
            if (toggle.Content is TextBlock label && label.Text != action)
            {
                label.Text = action;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                    toggle,
                    action.EndsWith("descanso", StringComparison.Ordinal)
                        ? action
                        : action + (focusSession.Phase == FocusPhase.Work ? " foco" : " descanso")
                );
            }
            bool progressLeft = focusSession.HasProgress(now);
            if (reset.IsEnabled != progressLeft)
                reset.IsEnabled = progressLeft;
            if (!progressLeft && confirmReset.Visibility == Visibility.Visible)
                confirmReset.Visibility = Visibility.Collapsed;
            bool timeSpent = focusSession.Remaining(now) < focusSession.Duration;
            string sessions = Ui.Count(
                focusSession.Completed,
                "sesión completada",
                "sesiones completadas"
            );
            string loss =
                focusSession.Completed > 0 && timeSpent
                    ? $"Se perderán {sessions} y el tiempo de esta fase."
                : focusSession.Completed > 0 ? $"Se perderán {sessions}."
                : "Se perderá el tiempo de esta fase.";
            SetText(confirmText, "¿Reiniciar el ciclo? " + loss);
        }
        update = Update;
        // Opening the panel only shows the current state; phases advance on the dock's tick.
        Update();
        panels.ShowLivePage(
            new(
                PageIds.Focus,
                "Tiempo para ti",
                "FOCO · DESCANSOS · RONDAS",
                body,
                Update,
                InitialFocus: toggle
            )
        );
    }

    public (FrameworkElement, Action?) BuildFocusTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Focus),
            open,
            MetricShape.CaptionSpacing,
            (value, caption, _, _, description) =>
            {
                var now = time.GetLocalNow();
                SetTileValue(value, FormatFocus());
                var state = FocusReading(now);
                SetText(caption, state.Caption);
                description.Set(state.Description);
            }
        );
}
