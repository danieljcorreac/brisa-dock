using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed partial class SessionFeature
{
    readonly Countdown countdown = new();
    bool timerFinished;

    TimeSpan TimerDuration => TimeSpan.FromSeconds(settings.TimerSeconds);

    TimerOptions TimerPreferences
    {
        get => settings.GetWidgetOptions(WidgetIds.Timer, new TimerOptions());
        set
        {
            settings.SetWidgetOptions(WidgetIds.Timer, value);
            preferences.Save();
        }
    }

    void TickLocalWidgets()
    {
        if (countdown.CompleteIfDue(time.GetLocalNow()))
        {
            timerFinished = true;
            SaveSessionState();
            // The notification is independent of the sound; quiet hours silence both.
            if (!notifications.QuietNow)
            {
                notifications.Notify(
                    "Temporizador",
                    $"Tiempo terminado ({DurationWords(settings.TimerSeconds)})."
                );
                if (settings.TimerSound)
                    DesktopUtilities.TimerAlert();
            }
        }
    }

    /// <summary>Spoken-style duration: "5 min", "1 h 30 min", "45 s".</summary>
    static string DurationWords(int seconds)
    {
        var value = TimeSpan.FromSeconds(seconds);
        var parts = new List<string>();
        if (value.TotalHours >= 1)
            parts.Add($"{(int)value.TotalHours} h");
        if (value.Minutes > 0)
            parts.Add($"{value.Minutes} min");
        if (value.Seconds > 0 || parts.Count == 0)
            parts.Add($"{value.Seconds} s");
        return string.Join(" ", parts);
    }

    /// <summary>Preset label: "5 minutos", "1 hora", "2 horas", otherwise "1 h 30 min".</summary>
    static string PresetName(int seconds) =>
        seconds % 3600 == 0 ? Ui.Count(seconds / 3600, "hora", "horas")
        : seconds < 3600 && seconds % 60 == 0 ? Ui.Count(seconds / 60, "minuto", "minutos")
        : DurationWords(seconds);

    /// <summary>Timer state, without the per-second value, for tile help text and the caption.</summary>
    (string Caption, string Description) TimerState(DateTimeOffset now)
    {
        if (timerFinished)
            return ("TERMINADO", "Tiempo terminado");
        if (countdown.Running)
            return (
                "EN MARCHA",
                "En marcha, termina a las "
                    + ClockFormat.Time(
                        now + countdown.Remaining(now),
                        settings.Clock12Hour,
                        seconds: false
                    )
            );
        var remaining = countdown.Remaining(now);
        return remaining < TimerDuration
            ? ("EN PAUSA", "En pausa, quedan " + DurationText(remaining))
            : ("TEMPORIZADOR", "Listo para " + DurationWords(settings.TimerSeconds));
    }

    public void ShowTimer()
    {
        // Opening the panel acknowledges a finished timer: the tile returns to the configured
        // duration while the panel still says the time is up until the next action.
        bool finishedNotice = timerFinished;
        if (timerFinished)
        {
            timerFinished = false;
            countdown.Set(TimerDuration);
            SaveSessionState();
            work.RefreshWidget(WidgetIds.Timer);
        }
        // Assigned once every control exists; actions call through them.
        Action? refresh = null,
            restoreInputs = null;
        var body = Ui.Stack(12);
        var display = Ui.Stack(10);
        display.HorizontalAlignment = HorizontalAlignment.Stretch;
        var timerCounter = Ui.Text("", 46, bold: true);
        timerCounter.HorizontalAlignment = HorizontalAlignment.Center;
        display.Children.Add(timerCounter);
        var timerStatus = Ui.Text("", 12, Ui.MutedColor);
        timerStatus.HorizontalAlignment = HorizontalAlignment.Center;
        display.Children.Add(timerStatus);
        var timerProgress = new QuotaMeter(0, 5, Ui.Palette.ProductivityProgress);
        display.Children.Add(timerProgress);
        body.Children.Add(Ui.Card(display));
        var controls = new Grid { ColumnSpacing = 8 };
        controls.ColumnDefinitions.Add(new());
        controls.ColumnDefinitions.Add(new());
        var timerToggle = Ui.Button(
            "Iniciar",
            "Iniciar temporizador",
            () =>
            {
                var now = time.GetLocalNow();
                if (countdown.Running)
                    countdown.Pause(now);
                else
                {
                    if (countdown.Remaining(now) <= TimeSpan.Zero)
                        countdown.Set(TimerDuration);
                    countdown.Start(now);
                    timerFinished = false;
                }
                finishedNotice = false;
                SaveSessionState();
                work.RefreshWidget(WidgetIds.Timer);
                refresh?.Invoke();
            },
            true
        );
        // The visible label already names the action; a fixed tooltip would go stale.
        ToolTipService.SetToolTip(timerToggle, null);
        controls.Children.Add(timerToggle);
        var restart = Ui.Button("Reiniciar", "Reiniciar temporizador", () =>
        {
            countdown.Set(TimerDuration);
            timerFinished = finishedNotice = false;
            SaveSessionState();
            work.RefreshWidget(WidgetIds.Timer);
            refresh?.Invoke();
            // Reiniciar disables itself at the full duration; keep focus on the primary action.
            timerToggle.Focus(FocusState.Programmatic);
        });
        Grid.SetColumn(restart, 1);
        controls.Children.Add(restart);
        body.Children.Add(controls);

        // Use a duration: keeps a running timer running with the new duration instead of
        // stopping it silently.
        void UseDuration(int seconds, bool start)
        {
            var now = time.GetLocalNow();
            bool running = countdown.Running;
            settings.TimerSeconds = Math.Clamp(seconds, 1, 359999);
            countdown.Set(TimerDuration);
            if (running || start)
                countdown.Start(now);
            timerFinished = finishedNotice = false;
            SaveSessionState();
            restoreInputs?.Invoke();
            work.RefreshWidget(WidgetIds.Timer);
            refresh?.Invoke();
        }

        var presetsHeader = Ui.Text("Favoritos", 12, Ui.MutedColor);
        body.Children.Add(presetsHeader);
        var presets = new Grid { ColumnSpacing = 6, RowSpacing = 6 };
        presets.ColumnDefinitions.Add(new());
        presets.ColumnDefinitions.Add(new());
        body.Children.Add(presets);
        void BuildPresets()
        {
            presets.Children.Clear();
            presets.RowDefinitions.Clear();
            presetsHeader.Visibility = presets.Visibility =
                settings.TimerPresets.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            int presetIndex = 0;
            foreach (int preset in settings.TimerPresets)
            {
                if (presetIndex % 2 == 0)
                    presets.RowDefinitions.Add(new() { Height = GridLength.Auto });
                string name = PresetName(preset);
                var cell = new Grid { ColumnSpacing = 2 };
                cell.ColumnDefinitions.Add(new());
                cell.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
                var favorite = Ui.Button(
                    name,
                    TimerPreferences.PresetStarts ? "Iniciar " + name : "Usar " + name,
                    () => UseDuration(preset, TimerPreferences.PresetStarts)
                );
                cell.Children.Add(favorite);
                var remove = Ui.Button(
                    Ui.Glyph("", 11, Ui.MutedColor),
                    "Quitar " + name + " de favoritos",
                    () =>
                    {
                        settings.TimerPresets = settings
                            .TimerPresets.Where(v => v != preset)
                            .ToList();
                        preferences.Save();
                        BuildPresets();
                        // Keep keyboard focus inside the list after the row disappears.
                        Control target =
                            presets.Children.Count > 0
                            && presets.Children[0] is Grid row
                            && row.Children[0] is Button first
                                ? first
                                : timerToggle;
                        target.Focus(FocusState.Programmatic);
                    }
                );
                remove.Padding = new Thickness(9, 11, 9, 11);
                remove.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(remove, 1);
                cell.Children.Add(remove);
                Grid.SetRow(cell, presetIndex / 2);
                Grid.SetColumn(cell, presetIndex % 2);
                presets.Children.Add(cell);
                presetIndex++;
            }
        }
        BuildPresets();

        var durationForm = Ui.Stack(10);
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
        durationForm.Children.Add(fields);
        int? EnteredSeconds()
        {
            double total = hours.Value * 3600 + minutes.Value * 60 + seconds.Value;
            return double.IsFinite(total) && total >= 1 ? (int)Math.Min(total, 359999) : null;
        }
        var durationActions = new Grid { ColumnSpacing = 8 };
        durationActions.ColumnDefinitions.Add(new());
        durationActions.ColumnDefinitions.Add(new());
        durationActions.Children.Add(Ui.Button("Usar esta duración", "Usar esta duración", () =>
            {
                if (EnteredSeconds() is int total)
                    UseDuration(total, start: false);
            }));
        var save = Ui.Button("Guardar en favoritos", "Guardar duración en favoritos", () =>
        {
            if (EnteredSeconds() is not int total)
                return;
            settings.TimerPresets = settings
                .TimerPresets.Where(v => v != total)
                .Append(total)
                .TakeLast(8)
                .ToList();
            preferences.Save();
            BuildPresets();
        });
        Grid.SetColumn(save, 1);
        durationActions.Children.Add(save);
        durationForm.Children.Add(durationActions);
        var presetStarts = new ToggleSwitch
        {
            Header = "Tocar un favorito lo inicia",
            IsOn = TimerPreferences.PresetStarts,
        };
        presetStarts.Toggled += (_, _) =>
        {
            if (TimerPreferences.PresetStarts == presetStarts.IsOn)
                return;
            TimerPreferences = TimerPreferences with { PresetStarts = presetStarts.IsOn };
            BuildPresets();
        };
        durationForm.Children.Add(presetStarts);
        var sound = new ToggleSwitch { Header = "Sonido al terminar", IsOn = settings.TimerSound };
        sound.Toggled += (_, _) =>
        {
            settings.TimerSound = sound.IsOn;
            preferences.Save();
        };
        durationForm.Children.Add(sound);
        body.Children.Add(
            new Expander
            {
                Header = "Duración y sonido",
                Content = durationForm,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }
        );
        body.Children.Add(
            Ui.Text(
                "Al terminar avisa aunque el sonido esté apagado; las horas silenciosas lo silencian. Al cerrar Brisa se conserva el tiempo restante y, al volver, el temporizador queda en pausa.",
                11,
                Ui.MutedColor
            )
        );
        bool shownFinished = false;
        refresh = Refresh;
        restoreInputs = RestoreInputValues;
        Refresh();
        panels.ShowLivePage(
            new(
                PageIds.Timer,
                "A tu ritmo",
                "TEMPORIZADOR",
                body,
                Refresh,
                InitialFocus: timerToggle
            )
        );

        void RestoreInputValues()
        {
            hours.Value = settings.TimerSeconds / 3600;
            minutes.Value = settings.TimerSeconds % 3600 / 60;
            seconds.Value = settings.TimerSeconds % 60;
        }

        void Refresh()
        {
            var now = time.GetLocalNow();
            var remaining = countdown.Remaining(now);
            bool finished = timerFinished || finishedNotice;
            SetText(timerCounter, DurationText(finished ? TimeSpan.Zero : remaining));
            timerProgress.Set(
                finished ? 100 : Math.Clamp(100 - remaining / TimerDuration * 100, 0, 100),
                Ui.Palette.ProductivityProgress,
                animate: false
            );
            SetText(
                timerStatus,
                finished ? "Tiempo terminado"
                    : countdown.Running ? TimerState(now).Description
                    : remaining < TimerDuration ? "En pausa"
                    : "Listo para empezar"
            );
            if (finished != shownFinished)
            {
                shownFinished = finished;
                timerCounter.Foreground = Ui.TextBrush(finished ? Ui.Accent : Ui.TextColor);
                // One pulse when the time runs out while the panel is open.
                if (finished && timerFinished)
                    Ui.Pulse(timerCounter, 1.06);
            }
            string action =
                countdown.Running ? "Pausar"
                : finished ? "Volver a iniciar"
                : remaining < TimerDuration ? "Continuar"
                : "Iniciar";
            if (timerToggle.Content is TextBlock label && label.Text != action)
            {
                label.Text = action;
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                    timerToggle,
                    action + " temporizador"
                );
            }
            // Reiniciar does nothing while the full duration is ready.
            bool canRestart = finished || countdown.Running || remaining < TimerDuration;
            if (restart.IsEnabled != canRestart)
                restart.IsEnabled = canRestart;
        }
    }

    public (FrameworkElement, Action?) BuildTimerTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Timer),
            open,
            MetricShape.Plain,
            (value, caption, _, _, description) =>
            {
                var now = time.GetLocalNow();
                SetTileValue(
                    value,
                    timerFinished ? "Listo ✓" : DurationText(countdown.Remaining(now))
                );
                var state = TimerState(now);
                SetText(caption, state.Caption);
                description.Set(state.Description);
            }
        );
}
