using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed partial class UsageService
{
    static readonly (string Id, string Name)[] Providers =
    [
        (WidgetIds.Claude, "Claude"),
        (WidgetIds.Chatgpt, "ChatGPT · Codex"),
    ];

    /// <summary>One aggregate cell: percentage with a 3 px meter, and a near-limit glyph.</summary>
    sealed class AggregateCell
    {
        readonly TextBlock number = Ui.Text("—", 11, Ui.MutedColor, true);
        readonly FontIcon warning = Ui.Glyph(ProviderPresentation.NearLimitGlyph, 8);
        readonly QuotaMeter meter;
        string? ink;

        public StackPanel Root { get; } = Ui.Stack(2);

        public AggregateCell()
        {
            var value = Ui.Stack(2, true);
            value.HorizontalAlignment = HorizontalAlignment.Center;
            warning.VerticalAlignment = VerticalAlignment.Center;
            warning.Visibility = Visibility.Collapsed;
            value.Children.Add(warning);
            value.Children.Add(number);
            number.TextWrapping = TextWrapping.NoWrap;
            Root.Children.Add(value);
            meter = new QuotaMeter(0, 3, Ui.MutedColor)
            {
                Width = 40,
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed,
            };
            Root.Children.Add(meter);
        }

        public void Set(string id, QuotaWindow? window, bool previous)
        {
            SetUsageText(number, UsageText.AggregateCell(window, previous));
            string color =
                window == null ? Ui.MutedColor : ProviderPresentation.Ink(window.UsedPercent);
            // The number stays in a text color; the meter and the warning glyph carry the level.
            string text = window == null || previous ? Ui.MutedColor : Ui.TextColor;
            if (ink != color + text)
            {
                ink = color + text;
                number.Foreground = Ui.TextBrush(text);
                warning.Foreground = Ui.MeterInk(color);
            }
            double opacity = ProviderPresentation.MeterOpacity(previous);
            if (meter.Opacity != opacity)
                meter.Opacity = warning.Opacity = opacity;
            var near =
                window != null && QuotaDisplay.NearLimit(window.UsedPercent)
                    ? Visibility.Visible
                    : Visibility.Collapsed;
            if (warning.Visibility != near)
                warning.Visibility = near;
            var shown = window == null ? Visibility.Collapsed : Visibility.Visible;
            // A meter that was hidden appears at its value; it never fills from zero.
            bool wasShown = meter.Visibility == Visibility.Visible;
            if (meter.Visibility != shown)
                meter.Visibility = shown;
            if (window != null)
                meter.Set(window.UsedPercent, color, animate: wasShown);
        }
    }

    public (FrameworkElement, Action?) BuildAggregateUsageTile(Action open)
    {
        var grid = new Grid
        {
            Width = 252,
            ColumnSpacing = 6,
            RowSpacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
        };
        grid.ColumnDefinitions.Add(new() { Width = new GridLength(48) });
        for (int i = 0; i < QuotaDisplay.AggregateColumnCount; i++)
            grid.ColumnDefinitions.Add(new());
        for (int i = 0; i < 3; i++)
            grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
        string[] headers = [QuotaWindows.ShortSession, QuotaWindows.Week, QuotaWindows.Fable];
        // Column headers only label readings: without any, the tile shows the status lines alone.
        var headerLabels = new List<TextBlock>();
        for (int i = 0; i < headers.Length; i++)
        {
            var label = Ui.Text(headers[i], 10, Ui.MutedColor);
            label.TextAlignment = TextAlignment.Center;
            Grid.SetColumn(label, i + 1);
            grid.Children.Add(label);
            headerLabels.Add(label);
        }
        var lines = new List<(string Id, AggregateCell[] Cells, TextBlock Status)>();
        int row = 1;
        foreach (var (id, _) in Providers)
        {
            var title = Ui.Text(UsageText.CompactName(id), 11, Ui.TextColor, true);
            Grid.SetRow(title, row);
            grid.Children.Add(title);
            var cells = new AggregateCell[QuotaDisplay.AggregateColumnCount];
            for (int column = 0; column < cells.Length; column++)
            {
                cells[column] = new AggregateCell();
                Grid.SetRow(cells[column].Root, row);
                Grid.SetColumn(cells[column].Root, column + 1);
                grid.Children.Add(cells[column].Root);
            }
            // Non-reading states: one muted line across the three columns instead of dashes.
            var status = Ui.Text("", 10, Ui.MutedColor);
            status.TextAlignment = TextAlignment.Center;
            status.TextWrapping = TextWrapping.NoWrap;
            status.TextTrimming = TextTrimming.CharacterEllipsis;
            status.Visibility = Visibility.Collapsed;
            Grid.SetRow(status, row);
            Grid.SetColumn(status, 1);
            Grid.SetColumnSpan(status, QuotaDisplay.AggregateColumnCount);
            grid.Children.Add(status);
            lines.Add((id, cells, status));
            row++;
        }
        var tile = tiles.Tile(grid, "Límites de Claude y Codex", open, 276);
        var description = new TileDescription(tile);
        var shown = new UsageSnapshot?[lines.Count];
        var shownEnabled = new bool[lines.Count];
        DateTimeOffset redrawAt = default;
        void Update()
        {
            var now = time.GetLocalNow();
            bool same = now < redrawAt;
            for (int i = 0; i < lines.Count; i++)
                same &=
                    ReferenceEquals(shown[i], data[lines[i].Id])
                    && shownEnabled[i] == Enabled(lines[i].Id);
            if (same)
                return;
            redrawAt = DateTimeOffset.MaxValue;
            var parts = new List<string>();
            bool anyPrevious = false,
                anyReading = false;
            for (int i = 0; i < lines.Count; i++)
            {
                var (id, cells, status) = lines[i];
                var snapshot = data[id];
                bool enabled = Enabled(id);
                shown[i] = snapshot;
                shownEnabled[i] = enabled;
                var next = QuotaDisplay.NextChange(snapshot, now);
                if (next < redrawAt)
                    redrawAt = next;
                var state = QuotaDisplay.StateOf(snapshot, now);
                bool reading = state is QuotaDisplayState.Current or QuotaDisplayState.Previous;
                bool previous = state == QuotaDisplayState.Previous;
                anyPrevious |= previous;
                anyReading |= reading;
                var columns = reading
                    ? QuotaDisplay.AggregateColumns(snapshot.Windows)
                    : new QuotaWindow?[cells.Length];
                for (int column = 0; column < cells.Length; column++)
                {
                    var visibility = reading ? Visibility.Visible : Visibility.Collapsed;
                    if (cells[column].Root.Visibility != visibility)
                        cells[column].Root.Visibility = visibility;
                    if (reading)
                        cells[column].Set(id, columns[column], previous);
                }
                SetUsageText(
                    status,
                    reading ? "" : UsageText.AggregateStatus(state, enabled, snapshot.Notice)
                );
                status.Visibility = reading ? Visibility.Collapsed : Visibility.Visible;
                parts.Add(UsageText.AggregateDescription(id, snapshot, enabled, now));
            }
            var headerVisibility = anyReading ? Visibility.Visible : Visibility.Collapsed;
            foreach (var label in headerLabels)
                if (label.Visibility != headerVisibility)
                    label.Visibility = headerVisibility;
            description.Set(
                UsageText.Sentences(parts) + (anyPrevious ? " " + UsageText.PreviousMarkerHelp : "")
            );
        }
        return (tile, Update);
    }

    public void ShowAggregateUsage()
    {
        var body = Ui.Stack(12);
        var updates = new List<Action>();
        RefreshAction? refresh = null;
        foreach (var (id, name) in Providers)
        {
            var content = Ui.Stack(10);
            var identity = Ui.Stack(10, true);
            identity.Children.Add(UsageLogo(id));
            var identityText = Ui.Stack(3);
            identityText.Children.Add(Ui.Text(name, 18, bold: true));
            var stateLabel = new QuotaStateLabel();
            identityText.Children.Add(stateLabel.Root);
            identity.Children.Add(identityText);
            content.Children.Add(identity);
            var message = Ui.Text("", 12, Ui.MutedColor);
            content.Children.Add(message);
            var rows = new QuotaRowList(QuotaRowSize.Compact);
            var rowsCard = rows.Host;
            content.Children.Add(rowsCard);
            var reading = Ui.Text("", 11, Ui.MutedColor);
            content.Children.Add(reading);
            content.Children.Add(
                Ui.Button("Conexión y detalle", "Configurar " + name, () => ShowUsage(id))
            );
            UsageSnapshot? shown = null;
            bool shownEnabled = false;
            DateTimeOffset redrawAt = default;
            updates.Add(() =>
            {
                var now = time.GetLocalNow();
                var snapshot = data[id];
                bool enabled = Enabled(id);
                if (ReferenceEquals(shown, snapshot) && shownEnabled == enabled && now < redrawAt)
                    return;
                shown = snapshot;
                shownEnabled = enabled;
                redrawAt = QuotaDisplay.NextChange(snapshot, now);
                var state = QuotaDisplay.StateOf(snapshot, now);
                bool hasReading = state is QuotaDisplayState.Current or QuotaDisplayState.Previous;
                stateLabel.Set(state, UsageText.Status(id, state, enabled, snapshot.Notice));
                string text = UsageText.Message(snapshot, enabled, now);
                SetUsageText(message, text);
                message.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
                rows.Update(
                    id,
                    hasReading ? snapshot.Windows : [],
                    state == QuotaDisplayState.Previous,
                    now
                );
                rowsCard.Visibility = rows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                reading.Visibility = snapshot.UpdatedAt.HasValue
                    ? Visibility.Visible
                    : Visibility.Collapsed;
                if (snapshot.UpdatedAt is { } updated)
                    SetUsageText(
                        reading,
                        snapshot.Source + "\nÚltima lectura " + UsageText.Reading(updated, now)
                    );
            });
            body.Children.Add(Ui.Card(content));
        }
        refresh = new RefreshAction(
            "Actualizar ambos",
            "Actualizar límites de IA",
            () => RefreshUsageAsync(true),
            Refresh,
            true
        );
        body.Children.Add(refresh.Button);
        void Refresh()
        {
            foreach (var update in updates)
                update();
            int connected = Providers.Count(p => Enabled(p.Id));
            refresh!.SetLabel(connected > 1 ? "Actualizar ambos" : "Actualizar");
            var visibility = connected == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (refresh.Button.Visibility != visibility)
                refresh.Button.Visibility = visibility;
            bool enabled = !refresh.Running;
            if (refresh.Button.IsEnabled != enabled)
                refresh.Button.IsEnabled = enabled;
        }
        Refresh();
        var page = new LiveDockPage(
            PageIds.AiLimits,
            "Tus límites de IA",
            "DOS PROVEEDORES · DATOS Y FUENTES SEPARADOS",
            body,
            Refresh
        );
        LivePageLayout.FollowHeight(panels, page, body);
        panels.ShowLivePage(page);
    }
}
