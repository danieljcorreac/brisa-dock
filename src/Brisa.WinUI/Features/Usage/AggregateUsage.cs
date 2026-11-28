using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    public (FrameworkElement, Action?) BuildAggregateUsageTile(Action open)
    {
        var grid = new Grid
        {
            Width = 252,
            ColumnSpacing = 6,
            RowSpacing = 3,
        };
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(48) });
        for (int i = 0; i < 3; i++)
            grid.ColumnDefinitions.Add(new());
        for (int i = 0; i < 3; i++)
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        for (int i = 0; i < 3; i++)
        {
            var label = Ui.Text(
                new[] { QuotaWindows.ShortSession, QuotaWindows.Week, QuotaWindows.Fable }[i],
                9,
                Ui.MutedColor
            );
            label.TextAlignment = TextAlignment.Center;
            Grid.SetColumn(label, i + 1);
            grid.Children.Add(label);
        }
        var numbers = new Dictionary<string, TextBlock[]>();
        int row = 1;
        foreach (
            var (id, name) in new[] { (WidgetIds.Claude, "Claude"), (WidgetIds.Chatgpt, "Codex") }
        )
        {
            var title = Ui.Text(name, 11, Ui.TextColor, true);
            Grid.SetRow(title, row);
            grid.Children.Add(title);
            numbers[id] = Enumerable
                .Range(0, 3)
                .Select(column =>
                {
                    var number = Ui.Text("—", 11, Ui.MutedColor, true);
                    number.TextAlignment = TextAlignment.Center;
                    Grid.SetRow(number, row);
                    Grid.SetColumn(number, column + 1);
                    grid.Children.Add(number);
                    return number;
                })
                .ToArray();
            row++;
        }
        void Update()
        {
            foreach (var (id, cells) in numbers)
            {
                var snapshot = data[id].WithFreshness(time.GetLocalNow());
                var windows = new[]
                {
                    snapshot.Windows.FirstOrDefault(w => w.DurationMinutes == 300),
                    snapshot.Windows.FirstOrDefault(w =>
                        QuotaWindows.DisplayKind(w) == QuotaWindowKind.Week
                    ),
                    snapshot.Windows.FirstOrDefault(w =>
                        QuotaWindows.KindOf(w.Label) == QuotaWindowKind.Fable
                    ),
                };
                for (int i = 0; i < cells.Length; i++)
                {
                    var window = windows[i];
                    cells[i].Text =
                        window == null
                            ? "—"
                            : $"{window.UsedPercent:0}%" + (snapshot.IsPreviousReading ? "*" : "");
                    cells[i].Foreground = Ui.Brush(
                        window == null || snapshot.IsPreviousReading
                            ? Ui.MutedColor
                            : UsageInk(id, window.UsedPercent)
                    );
                }
            }
        }
        return (tiles.Tile(grid, "Límites de Claude y Codex", open, 276), Update);
    }

    public void ShowAggregateUsage()
    {
        var body = Ui.Stack(12);
        var updates = new List<Action>();
        foreach (
            var (id, name) in new[]
            {
                (WidgetIds.Claude, "Claude"),
                (WidgetIds.Chatgpt, "ChatGPT · Codex"),
            }
        )
        {
            var content = Ui.Stack(8);
            content.Children.Add(Ui.Text(name, 20, bold: true));
            var message = Ui.Text("", 12, Ui.MutedColor);
            content.Children.Add(message);
            var reading = Ui.Text("", 10, Ui.MutedColor);
            content.Children.Add(reading);
            var rows = new List<(TextBlock Value, QuotaMeter Meter, TextBlock Reset)>();
            updates.Add(Update);
            void Update()
            {
                var snapshot = data[id].WithFreshness(time.GetLocalNow());
                SetUsageText(message, UsageNoticeText.Describe(snapshot));
                while (rows.Count > snapshot.Windows.Count)
                {
                    int index = 2 + (rows.Count - 1) * 3;
                    content.Children.RemoveAt(index + 2);
                    content.Children.RemoveAt(index + 1);
                    content.Children.RemoveAt(index);
                    rows.RemoveAt(rows.Count - 1);
                }
                for (int i = 0; i < snapshot.Windows.Count; i++)
                {
                    var window = snapshot.Windows[i];
                    string ink = snapshot.IsPreviousReading
                        ? Ui.MutedColor
                        : UsageInk(id, window.UsedPercent);
                    if (i == rows.Count)
                    {
                        var value = Ui.Text("", 13);
                        var meter = new QuotaMeter(window.UsedPercent, 4, ink);
                        var reset = Ui.Text("", 11, Ui.MutedColor);
                        int index = 2 + i * 3;
                        content.Children.Insert(index, value);
                        content.Children.Insert(index + 1, meter);
                        content.Children.Insert(index + 2, reset);
                        rows.Add((value, meter, reset));
                    }
                    var row = rows[i];
                    SetUsageText(
                        row.Value,
                        $"{QuotaShortLabel(window)} · {window.UsedPercent:0}% utilizado"
                    );
                    row.Meter.Set(window.UsedPercent, ink);
                    row.Reset.Visibility = window.ResetsAt.HasValue
                        ? Visibility.Visible
                        : Visibility.Collapsed;
                    if (window.DisplayReset is { } resetAt)
                        SetUsageText(
                            row.Reset,
                            "Reinicio: "
                                + resetAt.LocalDateTime.ToString(
                                    "ddd d MMM HH:mm",
                                    System.Globalization.CultureInfo.GetCultureInfo("es-ES")
                                )
                        );
                }
                reading.Visibility = snapshot.UpdatedAt.HasValue
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                if (snapshot.UpdatedAt is { } updated)
                    SetUsageText(
                        reading,
                        $"{snapshot.Source}\nLectura: {updated.LocalDateTime:dd/MM HH:mm}"
                            + (snapshot.IsPreviousReading ? " · ANTIGUA" : "")
                    );
            }
            content.Children.Add(
                Ui.Button("Conexión y detalle", "Configurar " + name, () => ShowUsage(id))
            );
            body.Children.Add(Ui.Card(content));
        }
        body.Children.Add(
            Ui.Button(
                "Actualizar ambos",
                "Actualizar límites de IA",
                () => _ = RefreshUsageAsync(true),
                true
            )
        );
        panels.ShowLivePage(
            new(
                PageIds.AiLimits,
                "Tus límites de IA",
                "DOS PROVEEDORES · DATOS Y FUENTES SEPARADOS",
                body,
                () =>
                {
                    foreach (var update in updates)
                        update();
                }
            )
        );
    }
}
