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

    readonly SessionCheckpointPolicy checkpoints = new(time);

    public void RegisterPeriodicWork(PeriodicWork periodic)
    {
        periodic.Register(DockTickSlot.LocalWidgets, TickLocalWidgets);
        periodic.Register(DockTickSlot.Productivity, TickProductivity);
    }

    void SaveSessionState() => SaveSessionState(flush: false);

    public void FlushSessionState() => SaveSessionState(flush: true);

    public void SaveSessionState(bool flush, bool propagateFailure = false)
    {
        checkpoints.Capture(settings, focusSession, countdown);
        persist(flush, propagateFailure);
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
}
