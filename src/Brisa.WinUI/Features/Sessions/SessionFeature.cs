using System.Diagnostics;
using System.Globalization;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed class SessionFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockNotifications notifications,
    IDockTiles tiles,
    TimeProvider time,
    Action<bool, bool> persist
)
{
    DockSettings settings => preferences.Settings;

    public void Restore()
    {
        countdown.Set(
            TimeSpan.FromSeconds(settings.TimerRemainingSeconds ?? settings.TimerSeconds)
        );
        focusSession = new(settings.Focus);
        focusSession.Restore(settings.FocusState);
    }

    FocusSession focusSession = new(new());
    DateTimeOffset lastSessionCheckpoint;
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

    public void FlushSessionState() => SaveSessionState(flush: true);

    public void SaveSessionState(bool flush, bool propagateFailure = false)
    {
        var now = time.GetLocalNow();
        lastSessionCheckpoint = now;
        settings.FocusState = focusSession.Snapshot(now);
        settings.TimerRemainingSeconds = countdown.Remaining(now).TotalSeconds;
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
                Stroke = Ui.Brush(Ui.Light ? "#467C6C" : "#B9E9D6"),
                StrokeThickness = 4,
                Opacity = .16,
            }
        );
        var focusRing = new ProgressRing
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
                work.Value = settings.Focus.WorkMinutes;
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

    readonly Countdown countdown = new();
    readonly Stopwatch chronometer = new();
    readonly List<TimeSpan> laps = [];
    bool timerFinished;

    static string DurationText(TimeSpan t) =>
        t.TotalHours >= 1
            ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    void TickLocalWidgets()
    {
        if (countdown.CompleteIfDue(time.GetLocalNow()))
        {
            timerFinished = true;
            SaveSessionState();
            if (settings.TimerSound && !notifications.QuietNow)
                DesktopUtilities.TimerAlert();
        }
    }

    public void ShowTimer()
    {
        var body = Ui.Stack(12);
        var display = Ui.Stack(10);
        display.HorizontalAlignment = HorizontalAlignment.Stretch;
        var timerCounter = Ui.Text(
            DurationText(countdown.Remaining(time.GetLocalNow())),
            46,
            bold: true
        );
        timerCounter.HorizontalAlignment = HorizontalAlignment.Center;
        display.Children.Add(timerCounter);
        var timerStatus = Ui.Text(
            timerFinished ? "Tiempo terminado"
                : countdown.Running ? "En marcha"
                : "En pausa · listo para continuar",
            12,
            Ui.MutedColor
        );
        timerStatus.HorizontalAlignment = HorizontalAlignment.Center;
        display.Children.Add(timerStatus);
        var timerProgress = new QuotaMeter(
            Math.Clamp(
                100
                    - countdown.Remaining(time.GetLocalNow()).TotalSeconds
                        / settings.TimerSeconds
                        * 100,
                0,
                100
            ),
            5,
            Ui.Light ? "#467C6C" : "#B9E9D6"
        );
        display.Children.Add(timerProgress);
        body.Children.Add(Ui.Card(display));
        var controls = new Grid { ColumnSpacing = 8 };
        controls.ColumnDefinitions.Add(new());
        controls.ColumnDefinitions.Add(new());
        var timerToggle = Ui.Button(
            countdown.Running ? "Pausar" : "Iniciar",
            "Iniciar o pausar temporizador",
            () =>
            {
                var now = time.GetLocalNow();
                if (countdown.Running)
                    countdown.Pause(now);
                else
                {
                    if (countdown.Remaining(now) <= TimeSpan.Zero)
                        countdown.Set(TimeSpan.FromSeconds(settings.TimerSeconds));
                    countdown.Start(now);
                    timerFinished = false;
                }
                SaveSessionState();
            },
            true
        );
        controls.Children.Add(timerToggle);
        timerToggle.Click += (_, _) => Refresh();
        var restart = Ui.Button("Reiniciar", "Reiniciar temporizador", () =>
        {
            countdown.Set(TimeSpan.FromSeconds(settings.TimerSeconds));
            timerFinished = false;
            SaveSessionState();
            Refresh();
        });
        Grid.SetColumn(restart, 1);
        controls.Children.Add(restart);
        body.Children.Add(controls);
        var fields = new Grid { ColumnSpacing = 8 };
        for (int i = 0; i < 3; i++)
            fields.ColumnDefinitions.Add(new());
        NumberBox Input(string title, int value, int max, int column)
        {
            var box = new NumberBox
            {
                Header = title,
                Value = value,
                Minimum = 0,
                Maximum = max,
                SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
                SmallChange = 1,
            };
            Grid.SetColumn(box, column);
            fields.Children.Add(box);
            return box;
        }
        var hours = Input("Horas", settings.TimerSeconds / 3600, 99, 0);
        var minutes = Input("Minutos", settings.TimerSeconds % 3600 / 60, 59, 1);
        var seconds = Input("Segundos", settings.TimerSeconds % 60, 59, 2);
        body.Children.Add(fields);
        body.Children.Add(Ui.Button("Usar esta duración", "Aplicar duración", () =>
            {
                double total = hours.Value * 3600 + minutes.Value * 60 + seconds.Value;
                if (!double.IsFinite(total) || total < 1)
                    return;
                settings.TimerSeconds = (int)Math.Clamp(total, 1, 359999);
                countdown.Set(TimeSpan.FromSeconds(settings.TimerSeconds));
                timerFinished = false;
                SaveSessionState();
                RestoreInputValues();
                Refresh();
            }));
        var presets = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        presets.ColumnDefinitions.Add(new());
        presets.ColumnDefinitions.Add(new());
        void BuildPresets()
        {
            presets.Children.Clear();
            presets.RowDefinitions.Clear();
            int presetIndex = 0;
            foreach (int preset in settings.TimerPresets)
            {
                if (presetIndex % 2 == 0)
                    presets.RowDefinitions.Add(new() { Height = GridLength.Auto });
                var favorite = Ui.Button(
                    DurationText(TimeSpan.FromSeconds(preset)),
                    "Duración " + preset + " segundos",
                    () =>
                    {
                        settings.TimerSeconds = preset;
                        countdown.Set(TimeSpan.FromSeconds(preset));
                        timerFinished = false;
                        SaveSessionState();
                        RestoreInputValues();
                        Refresh();
                    }
                );
                Grid.SetRow(favorite, presetIndex / 2);
                Grid.SetColumn(favorite, presetIndex % 2);
                presets.Children.Add(favorite);
                presetIndex++;
            }
        }
        BuildPresets();
        body.Children.Add(presets);
        body.Children.Add(
            Ui.Button("Guardar duración como favorita", "Guardar duración favorita", () =>
            {
                settings.TimerPresets = settings
                    .TimerPresets.Where(v => v != settings.TimerSeconds)
                    .Append(settings.TimerSeconds)
                    .TakeLast(8)
                    .ToList();
                preferences.Save();
                RestoreInputValues();
                BuildPresets();
                Refresh();
            })
        );
        var sound = new ToggleSwitch { Header = "Sonido al terminar", IsOn = settings.TimerSound };
        sound.Toggled += (_, _) =>
        {
            settings.TimerSound = sound.IsOn;
            preferences.Save();
        };
        body.Children.Add(sound);
        panels.ShowLivePage(new(PageIds.Timer, "A tu ritmo", "TEMPORIZADOR", body, Refresh));

        void RestoreInputValues()
        {
            hours.Value = settings.TimerSeconds / 3600;
            minutes.Value = settings.TimerSeconds % 3600 / 60;
            seconds.Value = settings.TimerSeconds % 60;
        }

        void Refresh()
        {
            var remaining = countdown.Remaining(time.GetLocalNow());
            SetText(timerCounter, DurationText(remaining));
            timerProgress.Set(
                Math.Clamp(100 - remaining.TotalSeconds / settings.TimerSeconds * 100, 0, 100),
                Ui.Light ? "#467C6C" : "#B9E9D6"
            );
            SetText(
                timerStatus,
                timerFinished ? "Tiempo terminado"
                    : countdown.Running ? "En marcha"
                    : "En pausa · listo para continuar"
            );
            if (timerToggle.Content is TextBlock label)
                SetText(
                    label,
                    countdown.Running ? "Pausar"
                        : timerFinished ? "Volver a iniciar"
                        : "Iniciar"
                );
        }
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

    public (FrameworkElement, Action?) BuildTimerTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Timer),
            open,
            MetricShape.Plain,
            (value, caption, _, _, _, _) =>
            {
                value.Text = timerFinished
                    ? "Listo ✓"
                    : DurationText(countdown.Remaining(time.GetLocalNow()));
                caption.Text = countdown.Running ? "EN MARCHA" : "TEMPORIZADOR";
            }
        );

    public (FrameworkElement, Action?) BuildStopwatchTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Stopwatch),
            open,
            MetricShape.Plain,
            (value, caption, _, _, _, _) =>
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
            (value, caption, _, _, _, _) =>
            {
                value.Text = FormatFocus();
                caption.Text = focusSession.Phase == FocusPhase.Work ? "FOCO" : "DESCANSO";
            }
        );
}
