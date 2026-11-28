using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.System;

namespace Brisa.WinUI;

internal sealed partial class CalendarFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockNotifications notifications,
    IDockWork work,
    IDockWindow windowServices,
    TimeProvider time
) : IResidentFeature
{
    DockSettings settings => preferences.Settings;
    DateTime calendarMonth = CalendarGrid.MonthOf(time.GetLocalNow().DateTime);
    DateTime selectedCalendarDate = time.GetLocalNow().Date;

    // Undo offered in the open calendar (archive, skip, import). Held in memory only: opening
    // the calendar afresh drops it and the change stands.
    (string Text, string Action, Action Undo)? undoOffer;

    DateTime Today => time.GetLocalNow().Date;

    sealed record DayCell(Button Button, Grid Content, TextBlock Number, Ellipse Dot)
    {
        public DateTime Date { get; set; }
    }

    /// <summary>
    /// Opens the calendar from a tile or shortcut: on today, unless the calendar is already on
    /// screen (then it keeps the browsed month and selection).
    /// </summary>
    public void OpenCalendar()
    {
        if (!panels.IsPageVisible(PageIds.Calendar))
        {
            selectedCalendarDate = Today;
            calendarMonth = CalendarGrid.MonthOf(selectedCalendarDate);
            undoOffer = null;
        }
        ShowCalendar();
    }

    public void ShowCalendar()
    {
        var zone = time.LocalTimeZone;
        selectedCalendarDate = CalendarGrid.Clamp(selectedCalendarDate);
        calendarMonth = CalendarGrid.MonthOf(selectedCalendarDate);
        var body = Ui.Stack(12);

        // Header: month, previous/next and today.
        var header = new Grid { ColumnSpacing = 6 };
        header.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var monthTitle = Ui.Text("", 17, bold: true);
        header.Children.Add(monthTitle);
        Action<CalendarMove>? shift = null;
        Action? goToday = null;
        Button Small(object content, string name, Action action, int column)
        {
            var button = Ui.Button(content, name, action);
            button.Padding = new Thickness(10, 6, 10, 6);
            button.MinWidth = 36;
            button.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(button, column);
            header.Children.Add(button);
            return button;
        }
        var previous = Small(
            Ui.Glyph("", 12),
            "Mes anterior",
            () => shift?.Invoke(CalendarMove.PreviousMonth),
            1
        );
        var next = Small(
            Ui.Glyph("", 12),
            "Mes siguiente",
            () => shift?.Invoke(CalendarMove.NextMonth),
            2
        );
        Small("Hoy", "Ir a hoy", () => goToday?.Invoke(), 3);
        body.Children.Add(header);

        // Month grid: weekday labels and 42 day cells updated in place.
        var month = Ui.Stack(4);
        var weekdays = new Grid { ColumnSpacing = 3 };
        string[] initials = ["L", "M", "X", "J", "V", "S", "D"];
        for (int column = 0; column < 7; column++)
        {
            weekdays.ColumnDefinitions.Add(new());
            var label = Ui.Text(initials[column], 11, Ui.MutedColor, true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(label, column);
            weekdays.Children.Add(label);
        }
        AutomationProperties.SetAccessibilityView(
            weekdays,
            Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw
        );
        month.Children.Add(weekdays);
        var days = new Grid
        {
            ColumnSpacing = 3,
            RowSpacing = 3,
            // Arrow keys are handled below: one tab stop, focus moves with the selection.
            XYFocusKeyboardNavigation = XYFocusKeyboardNavigationMode.Disabled,
        };
        for (int column = 0; column < 7; column++)
            days.ColumnDefinitions.Add(new());
        for (int row = 0; row < 6; row++)
            days.RowDefinitions.Add(new() { Height = GridLength.Auto });
        month.Children.Add(days);
        body.Children.Add(month);

        var transparent = Ui.Brush(DockColors.Transparent);
        var highlight = Ui.HighlightBrush();
        var highlightText = Ui.HighlightTextBrush();
        var text = Ui.TextBrush(Ui.TextColor);
        var marker = Ui.MeterInk(Ui.MetricAccent);
        var ring = Ui.MeterInk(Ui.MetricAccent);
        var grayText = Ui.MeterTrack();
        var cells = new DayCell[CalendarGrid.Days];
        Action<DayCell>? choose = null;
        Action<DayCell, KeyRoutedEventArgs>? key = null;
        for (int i = 0; i < cells.Length; i++)
        {
            var number = Ui.Text("", 13);
            number.HorizontalAlignment = HorizontalAlignment.Center;
            number.TextWrapping = TextWrapping.NoWrap;
            var dot = new Ellipse
            {
                Width = 4,
                Height = 4,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Margin = new Thickness(0, 0, 0, 3),
                Visibility = Visibility.Collapsed,
            };
            var content = new Grid
            {
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Stretch,
            };
            content.Children.Add(number);
            content.Children.Add(dot);
            DayCell? cell = null;
            var button = Ui.Button(content, "", () => choose?.Invoke(cell!));
            ToolTipService.SetToolTip(button, null);
            button.Padding = new Thickness(0, 0, 0, 0);
            button.Height = 36;
            button.CornerRadius = new CornerRadius(10);
            button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            button.VerticalContentAlignment = VerticalAlignment.Stretch;
            button.Background = transparent;
            button.BorderBrush = transparent;
            button.BorderThickness = new Thickness(1.5);
            cell = new DayCell(button, content, number, dot);
            button.KeyDown += (_, e) => key?.Invoke(cell, e);
            Grid.SetRow(button, i / 7);
            Grid.SetColumn(button, i % 7);
            days.Children.Add(button);
            cells[i] = cell;
        }

        // Selected day: heading, undo, events and add.
        var dayHeading = Ui.Stack(2);
        var dayTitle = Ui.Text("", 15, bold: true);
        var dayDetail = Ui.Text("", 12, Ui.MutedColor);
        dayHeading.Children.Add(dayTitle);
        dayHeading.Children.Add(dayDetail);
        body.Children.Add(dayHeading);

        var undoRow = new Grid { ColumnSpacing = 10 };
        undoRow.ColumnDefinitions.Add(new());
        undoRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var undoText = Ui.Text("", 12, Ui.MutedColor);
        undoRow.Children.Add(undoText);
        Action? showUndo = null;
        Action? reload = null;
        var undoButton = Ui.Button("Deshacer", "Deshacer", () =>
        {
            var offer = undoOffer;
            undoOffer = null;
            offer?.Undo();
            showUndo?.Invoke();
            reload?.Invoke();
            var focus = cells.FirstOrDefault(c => c.Date == selectedCalendarDate)?.Button;
            if (focus != null)
                Ui.FocusSoon(focus);
        });
        undoButton.Padding = new Thickness(12, 6, 12, 6);
        ToolTipService.SetToolTip(undoButton, null);
        Grid.SetColumn(undoButton, 1);
        undoRow.Children.Add(undoButton);
        var undoCard = Ui.Card(undoRow, 10);
        body.Children.Add(undoCard);
        void ShowUndo()
        {
            undoCard.Visibility = undoOffer == null ? Visibility.Collapsed : Visibility.Visible;
            if (undoOffer is not { } offer)
                return;
            undoText.Text = offer.Text;
            if (undoButton.Content is TextBlock label)
                label.Text = offer.Action;
            AutomationProperties.SetName(undoButton, offer.Action + ": " + offer.Text);
        }
        showUndo = ShowUndo;
        ShowUndo();

        var events = Ui.Stack(8);
        body.Children.Add(events);
        body.Children.Add(
            Ui.Button(
                "+ Añadir evento",
                "Añadir evento al calendario",
                () => ShowEventEditor(null),
                true
            )
        );

        // Pending tasks, soonest reminder first.
        var pending = settings
            .Tasks.Where(t => !t.Done && !t.Archived)
            .OrderBy(t => t.RemindAt ?? DateTimeOffset.MaxValue)
            .ToList();
        var tasks = Ui.Stack(6);
        tasks.Children.Add(
            Ui.Text(
                pending.Count > 3 ? $"TAREAS PENDIENTES · {pending.Count}" : "TAREAS PENDIENTES",
                11,
                Ui.MutedColor,
                true
            )
        );
        var now = time.GetLocalNow();
        foreach (var task in pending.Take(3))
        {
            var row = Ui.Stack(1);
            row.Children.Add(Ui.Text("○  " + task.Text, 12));
            if (task.RemindAt is { } at)
                row.Children.Add(
                    Ui.Text(
                        "     " + CoreText.TaskReminder(at, now, settings.Clock12Hour, Ui.Spanish),
                        11,
                        TaskSummary.IsOverdue(task, now) ? Ui.Palette.QuotaWarning : Ui.MutedColor
                    )
                );
            tasks.Children.Add(row);
        }
        if (pending.Count == 0)
            tasks.Children.Add(Ui.Text("Sin tareas pendientes.", 12, Ui.MutedColor));
        body.Children.Add(tasks);

        AddCalendarTools(body);

        // State and rendering ------------------------------------------------------------
        IReadOnlyList<CalendarOccurrence> occurrences = [];
        Dictionary<DateTime, int> counts = [];
        DateTime renderedToday = default;

        DateTimeOffset Instant(DateTime local) => new(local, zone.GetUtcOffset(local));

        void LoadMonth()
        {
            var start = CalendarGrid.Start(calendarMonth);
            occurrences = CalendarSchedule.Between(
                settings.Events,
                Instant(start),
                Instant(start.AddDays(CalendarGrid.Days))
            );
            counts = CalendarGrid.EventCounts(occurrences, start, CalendarGrid.Days, zone);
            string title = calendarMonth.ToString("MMMM yyyy", Ui.Spanish);
            monthTitle.Text = char.ToUpper(title[0], Ui.Spanish) + title[1..];
            previous.IsEnabled = calendarMonth > DateTime.MinValue;
            next.IsEnabled = calendarMonth < CalendarGrid.MonthOf(CalendarGrid.LastDay);
        }

        void RenderCells()
        {
            var start = CalendarGrid.Start(calendarMonth);
            var today = Today;
            renderedToday = today;
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                var date = start.AddDays(i);
                cell.Date = date;
                bool selected = date == selectedCalendarDate;
                bool isToday = date == today;
                bool inMonth = date.Month == calendarMonth.Month;
                int count = counts.GetValueOrDefault(date);
                string day = date.Day.ToString(Ui.Spanish);
                if (cell.Number.Text != day)
                    cell.Number.Text = day;
                cell.Number.FontWeight = isToday
                    ? Microsoft.UI.Text.FontWeights.Bold
                    : Microsoft.UI.Text.FontWeights.Normal;
                // Other months are dimmed; high contrast uses the system gray text instead, which
                // stays legible where reduced opacity would not.
                bool dimmed = !inMonth && !selected;
                cell.Number.Foreground =
                    selected ? highlightText
                    : dimmed && Ui.HighContrast ? grayText
                    : text;
                cell.Content.Opacity = dimmed && !Ui.HighContrast ? .42 : 1;
                cell.Button.Background = selected ? highlight : transparent;
                // Today keeps its ring when selected, drawn in the text colour of the fill.
                cell.Button.BorderBrush =
                    !isToday ? transparent
                    : selected ? highlightText
                    : ring;
                cell.Dot.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
                cell.Dot.Fill = selected ? highlightText : marker;
                cell.Button.IsTabStop = selected;
                AutomationProperties.SetName(
                    cell.Button,
                    date.ToString("D", Ui.Spanish)
                        + (isToday ? ", hoy" : "")
                        + (selected ? ", seleccionado" : "")
                        + (count > 0 ? ", " + Ui.Count(count, "evento", "eventos") : "")
                );
            }
        }

        void RenderDay(bool animate)
        {
            var day = selectedCalendarDate;
            var list = CalendarGrid.On(occurrences, day, zone);
            string format =
                day.Year == Today.Year ? "dddd, d 'de' MMMM" : "dddd, d 'de' MMMM 'de' yyyy";
            string title = day.ToString(format, Ui.Spanish);
            dayTitle.Text =
                (day == Today ? "Hoy · " : "") + char.ToUpper(title[0], Ui.Spanish) + title[1..];
            dayDetail.Text =
                list.Count == 0 ? "Sin eventos" : Ui.Count(list.Count, "evento", "eventos");
            events.Children.Clear();
            var at = time.GetLocalNow();
            int index = 0;
            foreach (var occurrence in list.Take(100))
            {
                var card = EventCard(occurrence, at, zone, Archive, Skip);
                events.Children.Add(card);
                if (animate && index < 3)
                    Ui.Slide(card, 0, 6, 150, index * 40);
                index++;
            }
            if (list.Count > 100)
                events.Children.Add(
                    Ui.Text("Se muestran los primeros 100 eventos del día.", 12, Ui.MutedColor)
                );
            // An empty list takes no room (and no spacing) between the heading and "Añadir".
            events.Visibility =
                events.Children.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        void Reload()
        {
            LoadMonth();
            RenderCells();
            RenderDay(false);
        }
        reload = Reload;

        void Select(DateTime date, FocusState? focus)
        {
            date = CalendarGrid.Clamp(date);
            var before = selectedCalendarDate;
            bool monthChanged = CalendarGrid.MonthOf(date) != calendarMonth;
            selectedCalendarDate = date;
            if (monthChanged)
            {
                calendarMonth = CalendarGrid.MonthOf(date);
                LoadMonth();
            }
            RenderCells();
            if (date != before || monthChanged)
                RenderDay(animate: true);
            if (monthChanged && days.IsLoaded)
                // Grid content only: slide 12 px in the direction of travel while fading in.
                Ui.Slide(days, date > before ? 12 : -12, 0, 150);
            // Keyboard moves, and clicks on a day of another month (its cell now shows another
            // date), keep focus on the selected day.
            var target = cells.FirstOrDefault(c => c.Date == date)?.Button;
            if (target != null && focus is { } state)
                target.Focus(state);
        }

        void Archive(CalendarEvent item)
        {
            if (!CalendarEvents.SetArchived(settings.Events, item.Id, true))
                return;
            preferences.Save();
            OfferUndo($"«{item.Title}» archivado.", "Deshacer", () =>
            {
                if (CalendarEvents.SetArchived(settings.Events, item.Id, false))
                    preferences.Save();
            });
            showUndo?.Invoke();
            Reload();
            Ui.FocusSoon(undoButton);
        }

        void Skip(CalendarOccurrence occurrence)
        {
            var before = occurrence.Series;
            if (
                !SaveOccurrenceChange(
                    () => CalendarSchedule.ChangeOccurrence(occurrence, null),
                    false
                )
            )
                return;
            OfferUndo($"Cita de «{occurrence.Title}» omitida.", "Deshacer", () =>
            {
                int at = settings.Events.FindIndex(e => e.Id == before.Id);
                if (at < 0)
                    return;
                settings.Events[at] = before;
                lastCalendarReminderCheck = DateTimeOffset.MinValue;
                preferences.Save();
            });
            showUndo?.Invoke();
            Reload();
            Ui.FocusSoon(undoButton);
        }

        choose = cell =>
            Select(
                cell.Date,
                CalendarGrid.MonthOf(cell.Date) != calendarMonth ? FocusState.Programmatic : null
            );
        key = (cell, e) =>
        {
            CalendarMove? move = e.Key switch
            {
                VirtualKey.Left => CalendarMove.PreviousDay,
                VirtualKey.Right => CalendarMove.NextDay,
                VirtualKey.Up => CalendarMove.PreviousWeek,
                VirtualKey.Down => CalendarMove.NextWeek,
                VirtualKey.PageUp => CalendarMove.PreviousMonth,
                VirtualKey.PageDown => CalendarMove.NextMonth,
                VirtualKey.Home => CalendarMove.WeekStart,
                VirtualKey.End => CalendarMove.WeekEnd,
                _ => null,
            };
            if (move is not { } step)
                return;
            e.Handled = true;
            Select(CalendarGrid.Move(cell.Date, step), FocusState.Keyboard);
        };
        shift = step => Select(CalendarGrid.Move(selectedCalendarDate, step), null);
        goToday = () => Select(Today, null);

        LoadMonth();
        RenderCells();
        RenderDay(false);

        void Refresh()
        {
            // A new day moves the today marker; nothing else changes on its own.
            if (Today == renderedToday)
                return;
            RenderCells();
            RenderDay(false);
        }

        var page = new LiveDockPage(
            PageIds.Calendar,
            "Hoy",
            "TU DÍA, DE UN VISTAZO",
            body,
            Refresh,
            InitialFocus: cells.First(c => c.Date == selectedCalendarDate).Button
        );
        // The day list grows and shrinks in place; the panel height follows it.
        LivePageLayout.FollowHeight(panels, page, body);
        panels.ShowLivePage(page);
    }

    void OfferUndo(string text, string action, Action undo) => undoOffer = (text, action, undo);
}
