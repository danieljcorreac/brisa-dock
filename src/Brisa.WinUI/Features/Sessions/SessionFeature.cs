using System.Diagnostics;
using System.Globalization;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed partial class SessionFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockNotifications notifications,
    IDockWork work,
    IDockTiles tiles,
    TimeProvider time,
    Action<bool, bool> persist
) : IResidentFeature
{
    DockSettings settings => preferences.Settings;

    public void Restore()
    {
        countdown.Set(
            SessionCheckpointPolicy.RestoredTimer(
                settings.TimerRemainingSeconds,
                settings.TimerSeconds
            )
        );
        focusSession = new(settings.Focus);
        focusSession.Restore(settings.FocusState);
    }

    FocusSession focusSession = new(new());
    readonly SessionCheckpointPolicy checkpoints = new(time);
    string FocusLabel =>
        focusSession.Phase switch
        {
            FocusPhase.ShortBreak => "Descanso corto",
            FocusPhase.LongBreak => "Descanso largo",
            _ => "Concentraci\u00f3n",
        };

    string FormatFocus() => DurationText(focusSession.Remaining(time.GetLocalNow()));

    public void RegisterPeriodicWork(PeriodicWork periodic)
    {
        periodic.Register(DockTickSlot.LocalWidgets, TickLocalWidgets);
        periodic.Register(DockTickSlot.Productivity, TickProductivity);
    }

    void TickProductivity()
    {
        var now = time.GetLocalNow();
        if (focusSession.Tick(now))
        {
            SaveSessionState();
            if (!notifications.QuietNow)
            {
                notifications.Notify(
                    "Foco",
                    FocusLabel + " \u00b7 " + focusSession.Duration.TotalMinutes + " min"
                );
                if (settings.TimerSound)
                    DesktopUtilities.TimerAlert();
            }
        }
        if (checkpoints.IsDue(focusSession, countdown, now))
            SaveSessionState();
    }

    void SaveSessionState() => SaveSessionState(flush: false);

    public void FlushSessionState() => SaveSessionState(flush: true);

    public void SaveSessionState(bool flush, bool propagateFailure = false)
    {
        checkpoints.Capture(settings, focusSession, countdown);
        persist(flush, propagateFailure);
    }

    public void ShowFocus()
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
            Foreground = Ui.MeterInk(Ui.Palette.FocusRing),
        };
        face.Children.Add(focusRing);
        var inside = Ui.Stack(3);
        inside.HorizontalAlignment = HorizontalAlignment.Center;
        inside.VerticalAlignment = VerticalAlignment.Center;
        var focusCounter = Ui.Text(FormatFocus(), 38, bold: true);
        focusCounter.HorizontalAlignment = HorizontalAlignment.Center;
        inside.Children.Add(focusCounter);
        var phase = Ui.Text(FocusLabel, 11, Ui.MutedColor);
        inside.Children.Add(phase);
        face.Children.Add(inside);
        body.Children.Add(face);
        var summary = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(summary);
        var toggle = Ui.Button(
            focusSession.Running ? "Pausar" : "Empezar",
            "Iniciar o pausar foco",
            () =>
            {
                focusSession.Toggle(time.GetLocalNow());
                SaveSessionState();
            },
            true
        );
        body.Children.Add(toggle);
        toggle.Click += (_, _) => Update();
        body.Children.Add(Ui.Button("Reiniciar ciclo", "Reiniciar ciclo de foco", () =>
            {
                focusSession.Reset();
                SaveSessionState();
                Update();
            }));
        var workMinutes = new NumberBox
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
        options.Children.Add(workMinutes);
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
                    Number(workMinutes.Value, 25),
                    Number(shortBreak.Value, 5),
                    Number(longBreak.Value, 15),
                    Number(rounds.Value, 4),
                    automatic.IsOn
                ).Normalize();
                focusSession.Configure(settings.Focus);
                SaveSessionState();
                workMinutes.Value = settings.Focus.WorkMinutes;
                shortBreak.Value = settings.Focus.ShortBreakMinutes;
                longBreak.Value = settings.Focus.LongBreakMinutes;
                rounds.Value = settings.Focus.Rounds;
                Update();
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
        panels.ShowLivePage(
            new(
                PageIds.Focus,
                "Tiempo para ti",
                "FOCO \u00b7 DESCANSOS \u00b7 RONDAS",
                body,
                Update
            )
        );
        TickProductivity();
        Update();

        void Update()
        {
            string value = FormatFocus();
            if (focusCounter.Text != value)
                focusCounter.Text = value;
            double progress = Math.Clamp(
                100
                    - focusSession.Remaining(time.GetLocalNow()).TotalSeconds
                        / focusSession.Duration.TotalSeconds
                        * 100,
                0,
                100
            );
            if (focusRing.Value != progress)
                focusRing.Value = progress;
            if (phase.Text != FocusLabel)
                phase.Text = FocusLabel;
            string status =
                $"{focusSession.Completed} sesiones completadas \u00b7 descanso largo cada {focusSession.Options.Rounds}";
            if (summary.Text != status)
                summary.Text = status;
            string action = focusSession.Running ? "Pausar" : "Empezar";
            if (toggle.Content is TextBlock label && label.Text != action)
                label.Text = action;
        }
    }

    readonly Stopwatch chronometer = new();
    readonly List<TimeSpan> laps = [];

    static string DurationText(TimeSpan t) =>
        t.TotalHours >= 1
            ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    /// <summary>
    /// Writes a compact tile value only when it changed, shrinking the font for text longer than
    /// five characters ("01:00:00") so it fits the 18 pt face.
    /// </summary>
    static void SetTileValue(TextBlock value, string text)
    {
        if (value.Text == text)
            return;
        value.Text = text;
        double size = TileTextFit.FontSize(text);
        if (value.FontSize != size)
            value.FontSize = size;
    }

    static void SetText(TextBlock label, string value)
    {
        if (label.Text != value)
            label.Text = value;
    }

    public void ShowStopwatch()
    {
        var body = Ui.Stack(12);
        var stopwatchCounter = Ui.Text(DurationText(chronometer.Elapsed), 48, bold: true);
        stopwatchCounter.TextAlignment = TextAlignment.Center;
        body.Children.Add(Ui.Card(stopwatchCounter));
        var toggle = Ui.Button(
            chronometer.IsRunning ? "Pausar" : "Iniciar",
            "Iniciar o pausar cronómetro",
            () =>
            {
                if (chronometer.IsRunning)
                    chronometer.Stop();
                else
                    chronometer.Start();
            },
            true
        );
        body.Children.Add(toggle);
        var lapRows = new List<UIElement>();
        int firstLap = body.Children.Count + 2;
        var lap = Ui.Button("Registrar vuelta", "Registrar vuelta", () =>
        {
            laps.Add(chronometer.Elapsed);
            AddLap(laps[^1], laps.Count);
        });
        lap.IsEnabled = chronometer.IsRunning;
        toggle.Click += (_, _) => Refresh();
        body.Children.Add(lap);
        body.Children.Add(Ui.Button("Reiniciar cronómetro y vueltas", "Reiniciar cronómetro", () =>
            {
                chronometer.Reset();
                laps.Clear();
                foreach (var row in lapRows)
                    body.Children.Remove(row);
                lapRows.Clear();
                Refresh();
            }));
        foreach (var (elapsed, index) in laps.Select((value, index) => (value, index)))
            AddLap(elapsed, index + 1);
        body.Children.Add(
            Ui.Text("Las vueltas se conservan durante esta sesión de Brisa.", 11, Ui.MutedColor)
        );
        panels.ShowLivePage(new(PageIds.Stopwatch, "Cada segundo", "CRONÓMETRO", body, Refresh));

        void AddLap(TimeSpan elapsed, int number)
        {
            var lapRow = new Grid { ColumnSpacing = 12 };
            lapRow.ColumnDefinitions.Add(new());
            lapRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            lapRow.Children.Add(Ui.Text($"Vuelta {number}", 12, Ui.MutedColor));
            var lapTime = Ui.Text(
                $"{DurationText(elapsed)}.{elapsed.Milliseconds:000}",
                13,
                bold: true
            );
            Grid.SetColumn(lapTime, 1);
            lapRow.Children.Add(lapTime);
            var card = Ui.Card(lapRow, 10);
            lapRows.Add(card);
            body.Children.Insert(firstLap, card);
        }

        void Refresh()
        {
            SetText(stopwatchCounter, DurationText(chronometer.Elapsed));
            if (toggle.Content is TextBlock label)
                SetText(label, chronometer.IsRunning ? "Pausar" : "Iniciar");
            if (lap.IsEnabled != chronometer.IsRunning)
                lap.IsEnabled = chronometer.IsRunning;
        }
    }

    public (FrameworkElement, Action?) BuildStopwatchTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Stopwatch),
            open,
            MetricShape.Plain,
            (value, caption, _, _, _) =>
            {
                value.Text = DurationText(chronometer.Elapsed);
                caption.Text = chronometer.IsRunning ? "CRONOMETRANDO" : "CRONÓMETRO";
            }
        );

    public (FrameworkElement, Action?) BuildFocusTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Focus),
            open,
            MetricShape.CaptionSpacing,
            (value, caption, _, _, _) =>
            {
                value.Text = FormatFocus();
                caption.Text = focusSession.Phase == FocusPhase.Work ? "FOCO" : "DESCANSO";
            }
        );
}
