using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed partial class SessionFeature
{
    StopwatchState? stopwatchState;
    StopwatchState chronometer => stopwatchState ??= new(time);

    /// <summary>Lap time with hundredths: "01:23,45".</summary>
    static string LapText(TimeSpan value) => $"{DurationText(value)},{value.Milliseconds / 10:00}";

    (string Caption, string Description) StopwatchReading()
    {
        int laps = chronometer.LapTotals.Count;
        string lapText = laps == 0 ? "" : ", " + Ui.Count(laps, "vuelta", "vueltas");
        return chronometer.Running ? ("EN MARCHA", "En marcha" + lapText)
            : chronometer.IsZero ? ("CRONÓMETRO", "A cero")
            : ("EN PAUSA", "En pausa en " + DurationText(chronometer.Elapsed) + lapText);
    }

    public void ShowStopwatch()
    {
        var body = Ui.Stack(12);
        var display = Ui.Stack(4);
        var counter = Ui.Text("", 48, bold: true);
        counter.HorizontalAlignment = HorizontalAlignment.Center;
        display.Children.Add(counter);
        var status = Ui.Text("", 12, Ui.MutedColor);
        status.HorizontalAlignment = HorizontalAlignment.Center;
        display.Children.Add(status);
        body.Children.Add(Ui.Card(display));
        Action? refresh = null;
        var controls = new Grid { ColumnSpacing = 8 };
        controls.ColumnDefinitions.Add(new());
        controls.ColumnDefinitions.Add(new());
        var toggle = Ui.Button(
            "Iniciar",
            "Iniciar cronómetro",
            () =>
            {
                if (chronometer.Running)
                    chronometer.Pause();
                else
                    chronometer.Start();
                work.RefreshWidget(WidgetIds.Stopwatch);
                refresh?.Invoke();
            },
            true
        );
        // The visible label names the action; a fixed tooltip would go stale.
        ToolTipService.SetToolTip(toggle, null);
        controls.Children.Add(toggle);
        var lapList = Ui.Stack(6);
        int shownLaps = -1;
        var lap = Ui.Button("Vuelta", "Registrar vuelta", () =>
        {
            if (chronometer.Lap())
                refresh?.Invoke();
        });
        Grid.SetColumn(lap, 1);
        controls.Children.Add(lap);
        body.Children.Add(controls);
        var reset = Ui.Button("Reiniciar", "Reiniciar cronómetro y vueltas", () =>
        {
            chronometer.Reset();
            work.RefreshWidget(WidgetIds.Stopwatch);
            refresh?.Invoke();
        });
        body.Children.Add(reset);

        // A reset keeps the time and laps until the next start.
        var undoRow = new Grid { ColumnSpacing = 10 };
        undoRow.ColumnDefinitions.Add(new());
        undoRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        undoRow.Children.Add(Ui.Text("Cronómetro reiniciado.", 12, Ui.MutedColor));
        var undo = Ui.Button("Deshacer", "Deshacer reiniciar cronómetro", () =>
        {
            chronometer.UndoReset();
            work.RefreshWidget(WidgetIds.Stopwatch);
            refresh?.Invoke();
            Ui.FocusSoon(toggle);
        });
        undo.Padding = new Thickness(12, 6, 12, 6);
        Grid.SetColumn(undo, 1);
        undoRow.Children.Add(undo);
        var undoCard = Ui.Card(undoRow, 10);
        body.Children.Add(undoCard);

        var lapHeader = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(lapHeader);
        body.Children.Add(lapList);
        body.Children.Add(
            Ui.Text(
                $"Las vueltas se conservan mientras Brisa esté abierta, hasta {StopwatchState.MaxLaps}.",
                11,
                Ui.MutedColor
            )
        );

        FrameworkElement LapCard(LapRow row)
        {
            var grid = new Grid { ColumnSpacing = 12 };
            grid.ColumnDefinitions.Add(new());
            grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var name = Ui.Stack(1);
            name.Children.Add(Ui.Text($"Vuelta {row.Number}", 12, Ui.MutedColor));
            string? mark =
                row.Fastest ? "Más rápida"
                : row.Slowest ? "Más lenta"
                : null;
            if (mark != null)
                name.Children.Add(
                    Ui.Text(
                        mark,
                        11,
                        row.Fastest ? Ui.Accent : Ui.Palette.MetricWarning,
                        bold: true
                    )
                );
            grid.Children.Add(name);
            var times = Ui.Stack(1);
            times.HorizontalAlignment = HorizontalAlignment.Right;
            var split = Ui.Text(LapText(row.Split), 14, bold: true);
            split.HorizontalAlignment = HorizontalAlignment.Right;
            times.Children.Add(split);
            var total = Ui.Text("Total " + LapText(row.Total), 11, Ui.MutedColor);
            total.HorizontalAlignment = HorizontalAlignment.Right;
            times.Children.Add(total);
            Grid.SetColumn(times, 1);
            grid.Children.Add(times);
            var card = Ui.Card(grid, 10);
            AutomationProperties.SetName(
                card,
                $"Vuelta {row.Number}, {LapText(row.Split)}, total {LapText(row.Total)}"
                    + (mark == null ? "" : ", " + mark.ToLower(Ui.Spanish))
            );
            return card;
        }

        void Refresh()
        {
            SetText(counter, DurationText(chronometer.Elapsed));
            SetText(
                status,
                chronometer.Running ? "En marcha"
                    : chronometer.IsZero ? "Listo"
                    : "En pausa"
            );
            string action =
                chronometer.Running ? "Pausar"
                : chronometer.IsZero ? "Iniciar"
                : "Continuar";
            if (toggle.Content is TextBlock label && label.Text != action)
            {
                label.Text = action;
                AutomationProperties.SetName(toggle, action + " cronómetro");
            }
            if (lap.IsEnabled != chronometer.CanLap)
                lap.IsEnabled = chronometer.CanLap;
            // The undo offer appears first so focus can move to it when Reiniciar disables.
            var undoVisibility = chronometer.CanUndoReset
                ? Visibility.Visible
                : Visibility.Collapsed;
            if (undoCard.Visibility != undoVisibility)
                undoCard.Visibility = undoVisibility;
            if (reset.IsEnabled == chronometer.IsZero)
            {
                // Keep focus on the primary action when Reiniciar disables itself.
                bool hadFocus = reset.FocusState != FocusState.Unfocused;
                reset.IsEnabled = !chronometer.IsZero;
                if (hadFocus)
                    Ui.FocusSoon(chronometer.CanUndoReset ? undo : toggle);
            }
            int count = chronometer.LapTotals.Count;
            if (count == shownLaps)
                return;
            bool added = shownLaps >= 0 && count == shownLaps + 1;
            shownLaps = count;
            lapHeader.Text = count == 0 ? "" : Ui.Count(count, "vuelta", "vueltas");
            lapHeader.Visibility = count == 0 ? Visibility.Collapsed : Visibility.Visible;
            // Rows are rebuilt so the fastest and slowest marks stay right; only the new lap
            // slides in.
            lapList.Children.Clear();
            foreach (var row in StopwatchState.Rows(chronometer.LapTotals))
                lapList.Children.Add(LapCard(row));
            if (added && lapList.Children.Count > 0)
                Ui.Enter((FrameworkElement)lapList.Children[0], 6);
        }
        refresh = Refresh;
        Refresh();
        var page = new LiveDockPage(
            PageIds.Stopwatch,
            "Cada segundo",
            "CRONÓMETRO",
            body,
            Refresh,
            InitialFocus: toggle
        );
        // New laps and the undo offer grow the page; the panel height follows.
        LivePageLayout.FollowHeight(panels, page, body);
        panels.ShowLivePage(page);
    }

    public (FrameworkElement, Action?) BuildStopwatchTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Stopwatch),
            open,
            MetricShape.Plain,
            (value, caption, _, _, description) =>
            {
                SetTileValue(value, DurationText(chronometer.Elapsed));
                var reading = StopwatchReading();
                SetText(caption, reading.Caption);
                description.Set(reading.Description);
            }
        );
}
