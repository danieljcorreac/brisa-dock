using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    const int HistoryPageSize = 10;
    string quotaHistoryProvider = WidgetIds.Claude;
    public string QuotaHistoryProvider => quotaHistoryProvider;

    /// <summary>
    /// A trend chart drawn at the width it is given: 0/50/100 labels, a dashed line at the alert
    /// threshold when alerts are on, and one polyline per segment (a reset or source change
    /// breaks the line).
    /// </summary>
    FrameworkElement HistoryChart(IReadOnlyList<IReadOnlyList<QuotaSample>> segments)
    {
        const double height = 96;
        const double left = 30;
        const double top = 6;
        const double bottom = 6;
        var samples = segments.SelectMany(s => s).ToArray();
        var canvas = new Canvas { Height = height };
        var host = new Grid { Height = height, HorizontalAlignment = HorizontalAlignment.Stretch };
        host.Children.Add(canvas);
        double drawnWidth = -1;
        int drawnThreshold = -1;
        bool drawnAlerts = false;
        double Y(double percent) => top + (height - top - bottom) * (1 - percent / 100);
        void Draw()
        {
            double width = host.ActualWidth;
            if (
                width <= left + 10
                || width == drawnWidth
                    && drawnThreshold == settings.QuotaAlertPercent
                    && drawnAlerts == settings.QuotaAlerts
            )
                return;
            drawnWidth = width;
            drawnThreshold = settings.QuotaAlertPercent;
            drawnAlerts = settings.QuotaAlerts;
            canvas.Children.Clear();
            double right = width - 4;
            foreach (double percent in new[] { 0d, 50d, 100d })
            {
                canvas.Children.Add(
                    new Line
                    {
                        X1 = left,
                        X2 = right,
                        Y1 = Y(percent),
                        Y2 = Y(percent),
                        Stroke = Ui.MeterTrack(Ui.Palette.HistoryGrid),
                        StrokeThickness = 1,
                    }
                );
                var label = Ui.Text(percent.ToString("0", Ui.Spanish), 9, Ui.MutedColor);
                label.Width = left - 6;
                label.TextAlignment = TextAlignment.Right;
                Canvas.SetTop(label, Y(percent) - 7);
                canvas.Children.Add(label);
            }
            if (settings.QuotaAlerts)
                canvas.Children.Add(
                    new Line
                    {
                        X1 = left,
                        X2 = right,
                        Y1 = Y(settings.QuotaAlertPercent),
                        Y2 = Y(settings.QuotaAlertPercent),
                        Stroke = Ui.MeterInk(Ui.Palette.QuotaWarning),
                        StrokeThickness = 1,
                        StrokeDashArray = [4, 3],
                    }
                );
            double elapsed = (samples[^1].At - samples[0].At).TotalSeconds;
            double X(QuotaSample s) =>
                elapsed <= 0
                    ? (left + right) / 2
                    : left + 4 + (right - left - 8) * (s.At - samples[0].At).TotalSeconds / elapsed;
            foreach (var segment in segments)
            {
                var points = new PointCollection();
                foreach (var sample in segment)
                    points.Add(new Point(X(sample), Y(sample.UsedPercent)));
                canvas.Children.Add(
                    new Polyline
                    {
                        Points = points,
                        Stroke = Ui.MeterInk(Ui.Palette.HistoryTrace),
                        StrokeThickness = 2,
                        StrokeLineJoin = PenLineJoin.Round,
                    }
                );
                foreach (var sample in segment)
                {
                    var dot = new Ellipse
                    {
                        Width = 5,
                        Height = 5,
                        Fill = Ui.MeterInk(Ui.Palette.HistoryTrace),
                    };
                    Canvas.SetLeft(dot, X(sample) - 2.5);
                    Canvas.SetTop(dot, Y(sample.UsedPercent) - 2.5);
                    canvas.Children.Add(dot);
                }
            }
        }
        host.SizeChanged += (_, _) => Draw();
        redrawCharts.Add(() =>
        {
            drawnWidth = -1;
            Draw();
        });
        return host;
    }

    readonly List<Action> redrawCharts = [];

    public void ShowUsageHistory(string provider)
    {
        quotaHistoryProvider = provider;
        redrawCharts.Clear();
        var body = Ui.Stack(12);
        var history = settings.QuotaHistory.Where(s => s.Provider == provider).ToArray();
        Control? initialFocus = null;
        if (history.Length == 0)
        {
            var empty = Ui.Stack(10);
            empty.Children.Add(Ui.Text("Aún no hay lecturas reales.", 14, bold: true));
            empty.Children.Add(
                Ui.Text(
                    "Cuando el proveedor esté conectado, cada lectura se guardará aquí.",
                    12,
                    Ui.MutedColor
                )
            );
            var connect = Ui.Button(
                "Conectar",
                "Conectar " + UsageText.ProviderName(provider),
                () => ShowUsage(provider),
                true
            );
            empty.Children.Add(connect);
            initialFocus = connect;
            body.Children.Add(Ui.Card(empty, 14));
        }
        foreach (var label in history.Select(s => s.Window).Distinct())
        {
            var segments = UsageHistory.Trend(settings.QuotaHistory, provider, label);
            var samples = segments.SelectMany(s => s).ToArray();
            if (samples.Length == 0)
                continue;
            string name = UsageText.ShortLabel(label);
            var trend = Ui.Stack(6);
            var heading = new Grid();
            heading.ColumnDefinitions.Add(new());
            heading.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            heading.Children.Add(Ui.Text(name, 14, bold: true));
            var last = Ui.Text(UsageText.Percent(samples[^1].UsedPercent), 16, bold: true);
            Grid.SetColumn(last, 1);
            heading.Children.Add(last);
            trend.Children.Add(heading);
            var chart = HistoryChart(segments);
            AutomationProperties.SetName(
                chart,
                $"Historial de {name}: escala de 0 a 100 por ciento, {samples.Length} lecturas, última {samples[^1].UsedPercent:0} por ciento"
            );
            trend.Children.Add(chart);
            trend.Children.Add(
                Ui.Text(
                    $"{samples[0].At.LocalDateTime:dd/MM HH:mm} → {samples[^1].At.LocalDateTime:dd/MM HH:mm}",
                    11,
                    Ui.MutedColor
                )
            );
            body.Children.Add(Ui.Card(trend, 14));
        }
        if (history.Length > 0)
            body.Children.Add(
                Ui.Text(
                    "Cada punto es una lectura guardada. La línea se interrumpe al cambiar el reinicio o la fuente; los datos siguen debajo.",
                    11,
                    Ui.MutedColor
                )
            );
        // One line per reading, newest first, ten at a time.
        var readings = history.Reverse().ToArray();
        var list = Ui.Stack(0);
        int listed = 0;
        Button? back = null;
        Button? more = null;
        void ShowMore()
        {
            foreach (var reading in readings.Skip(listed).Take(HistoryPageSize))
            {
                var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(0, 7, 0, 7) };
                row.ColumnDefinitions.Add(new() { Width = new GridLength(64) });
                row.ColumnDefinitions.Add(new() { Width = new GridLength(48) });
                row.ColumnDefinitions.Add(new());
                var window = Ui.Text(UsageText.ShortLabel(reading.Window), 12);
                window.TextWrapping = TextWrapping.NoWrap;
                window.TextTrimming = TextTrimming.CharacterEllipsis;
                row.Children.Add(window);
                var value = Ui.Text(UsageText.Percent(reading.UsedPercent), 12, bold: true);
                value.TextAlignment = TextAlignment.Right;
                Grid.SetColumn(value, 1);
                row.Children.Add(value);
                var when = Ui.Text(
                    reading.At.LocalDateTime.ToString("dd/MM HH:mm", Ui.Spanish)
                        + (reading.Source is { Length: > 0 } source ? " · " + source : ""),
                    11,
                    Ui.MutedColor
                );
                when.TextWrapping = TextWrapping.NoWrap;
                when.TextTrimming = TextTrimming.CharacterEllipsis;
                Grid.SetColumn(when, 2);
                row.Children.Add(when);
                var line = new Border
                {
                    Child = row,
                    BorderThickness = new Thickness(0, listed == 0 ? 0 : 1, 0, 0),
                    BorderBrush = Ui.TextBrush(Ui.Palette.Hairline),
                };
                list.Children.Add(line);
                if (list.IsLoaded)
                    Ui.Slide(line, 0, 0, 150);
                listed++;
            }
            if (more != null && listed >= readings.Length)
                more.Visibility = Visibility.Collapsed;
        }
        if (readings.Length > 0)
        {
            var listCard = Ui.Stack(4);
            listCard.Children.Add(Ui.Text("LECTURAS", 11, Ui.MutedColor, true));
            listCard.Children.Add(list);
            ShowMore();
            if (listed < readings.Length)
            {
                more = Ui.Button("Mostrar más", "Mostrar más lecturas", () =>
                {
                    ShowMore();
                    if (more!.Visibility == Visibility.Collapsed && back != null)
                        Ui.FocusSoon(back);
                });
                more.Margin = new Thickness(0, 6, 0, 0);
                listCard.Children.Add(more);
            }
            body.Children.Add(Ui.Card(listCard, 14));
        }
        body.Children.Add(
            Ui.Text(
                "Sólo se guardan porcentajes, ventanas y fechas facilitados por el conector. No se guardan conversaciones ni credenciales.",
                11,
                Ui.MutedColor
            )
        );
        var alerts = new ToggleSwitch
        {
            Header = "Avisos de cuota",
            IsOn = settings.QuotaAlerts,
            OnContent = "Activados",
            OffContent = "Desactivados",
        };
        var threshold = new NumberBox
        {
            Header = "Avisar desde (%)",
            Minimum = 50,
            Maximum = 100,
            Value = settings.QuotaAlertPercent,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
            IsEnabled = settings.QuotaAlerts,
        };
        string AlertsHeader() =>
            settings.QuotaAlerts
                ? $"Avisos de cuota · desde {settings.QuotaAlertPercent} %"
                : "Avisos de cuota · desactivados";
        var alertsHeader = Ui.Text(AlertsHeader(), 14);
        alerts.Toggled += (_, _) =>
        {
            settings.QuotaAlerts = alerts.IsOn;
            alertsHeader.Text = AlertsHeader();
            threshold.IsEnabled = alerts.IsOn;
            preferences.Save();
            foreach (var redraw in redrawCharts)
                redraw();
        };
        threshold.ValueChanged += (_, _) =>
        {
            if (double.IsFinite(threshold.Value))
            {
                settings.QuotaAlertPercent = (int)threshold.Value;
                alertsHeader.Text = AlertsHeader();
                preferences.Save();
                foreach (var redraw in redrawCharts)
                    redraw();
            }
        };
        var alertOptions = Ui.Stack(12);
        alertOptions.Children.Add(alerts);
        alertOptions.Children.Add(threshold);
        alertOptions.Children.Add(
            Ui.Text(
                "Un aviso por ventana y reinicio; necesita una fecha de reinicio conocida. El historial local de Claude Desktop no la incluye. Respeta las horas silenciosas y requiere la bandeja activa. Windows puede silenciar la notificación.",
                11,
                Ui.MutedColor
            )
        );
        body.Children.Add(
            new Expander
            {
                Header = alertsHeader,
                Content = alertOptions,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }
        );
        back = Ui.Button("Volver a la conexión", "Volver al proveedor", () => ShowUsage(provider));
        body.Children.Add(back);
        var page = new LiveDockPage(
            PageIds.QuotaHistory,
            "Historial y avisos",
            provider == WidgetIds.Claude ? "CLAUDE" : "CHATGPT · CODEX",
            body,
            () => { },
            InitialFocus: initialFocus
        );
        LivePageLayout.FollowHeight(panels, page, body);
        panels.ShowLivePage(page);
    }
}
