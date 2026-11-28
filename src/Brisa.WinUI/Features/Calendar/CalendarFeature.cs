using System.Globalization;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Media.Control;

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
    DateTime calendarMonth = new(
        time.GetLocalNow().DateTime.Year,
        time.GetLocalNow().DateTime.Month,
        1
    );
    DateTime selectedCalendarDate = time.GetLocalNow().Date;

    public void ShowCalendar()
    {
        var body = Ui.Stack(12);
        body.Children.Add(
            Ui.Text(
                time.GetLocalNow().DateTime.ToString("D", CultureInfo.GetCultureInfo("es-ES")),
                15
            )
        );
        var navigation = new Grid { ColumnSpacing = 6 };
        navigation.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        navigation.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        navigation.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        navigation.Children.Add(
            Ui.Text(
                calendarMonth.ToString("MMMM yyyy", CultureInfo.GetCultureInfo("es-ES")),
                17,
                bold: true
            )
        );
        var previous = Ui.Button("‹", "Mes anterior", () =>
        {
            calendarMonth = calendarMonth.AddMonths(-1);
            ShowCalendar();
        });
        previous.IsEnabled = calendarMonth.Year > 1 || calendarMonth.Month > 1;
        Grid.SetColumn(previous, 1);
        navigation.Children.Add(previous);
        var next = Ui.Button("›", "Mes siguiente", () =>
        {
            calendarMonth = calendarMonth.AddMonths(1);
            ShowCalendar();
        });
        next.IsEnabled = calendarMonth.Year < 9999 || calendarMonth.Month < 12;
        Grid.SetColumn(next, 2);
        navigation.Children.Add(next);
        body.Children.Add(navigation);
        var calendar = new Grid { ColumnSpacing = 3, RowSpacing = 3 };
        for (int column = 0; column < 7; column++)
            calendar.ColumnDefinitions.Add(new());
        for (int r = 0; r < 7; r++)
            calendar.RowDefinitions.Add(new() { Height = GridLength.Auto });
        var weekdays = new[] { "L", "M", "X", "J", "V", "S", "D" };
        for (int column = 0; column < 7; column++)
        {
            var label = Ui.Text(weekdays[column], 11, Ui.MutedColor, true);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(label, column);
            calendar.Children.Add(label);
        }
        var gridStart = CalendarProgress.GridStart(calendarMonth);
        var monthEvents = CalendarSchedule.Between(
            settings.Events,
            new DateTimeOffset(gridStart),
            new DateTimeOffset(gridStart.AddDays(42))
        );
        for (int i = 0; i < 42; i++)
        {
            var date = gridStart.AddDays(i);
            bool selected = date.Date == selectedCalendarDate.Date;
            var text = Ui.Text(
                date.Day.ToString()
                    + (
                        monthEvents.Any(e =>
                            e.Start.LocalDateTime.Date <= date.Date
                            && e.End.LocalDateTime > date.Date
                        )
                            ? " ·"
                            : ""
                    ),
                13,
                selected ? Ui.Palette.SelectedDayText
                    : date.Month == calendarMonth.Month ? Ui.TextColor
                    : Ui.MutedColor,
                date.Date == time.GetLocalNow().Date
            );
            var day = Ui.Button(
                text,
                date.ToString("D", CultureInfo.GetCultureInfo("es-ES")),
                () =>
                {
                    selectedCalendarDate = date;
                    ShowCalendar();
                },
                selected
            );
            day.Padding = new Thickness(3);
            day.Height = 35;
            day.CornerRadius = new CornerRadius(10);
            if (date.Date == time.GetLocalNow().Date && !selected)
            {
                day.BorderBrush = Ui.Brush(Ui.MetricAccent);
                day.BorderThickness = new Thickness(1);
            }
            Grid.SetRow(day, 1 + i / 7);
            Grid.SetColumn(day, i % 7);
            calendar.Children.Add(day);
        }
        body.Children.Add(calendar);
        body.Children.Add(
            Ui.Text(
                selectedCalendarDate.ToString("D", CultureInfo.GetCultureInfo("es-ES")),
                12,
                Ui.MutedColor
            )
        );
        body.Children.Add(Ui.Button("Volver a hoy", "Ir a hoy", () =>
            {
                selectedCalendarDate = time.GetLocalNow().Date;
                calendarMonth = new(
                    time.GetLocalNow().DateTime.Year,
                    time.GetLocalNow().DateTime.Month,
                    1
                );
                ShowCalendar();
            }));
        var remaining = settings.Tasks.Where(t => !t.Done).Take(3).ToList();
        body.Children.Add(
            Ui.Text(
                remaining.Count > 0 ? "TAREAS PENDIENTES" : "Un día por delante.",
                11,
                Ui.MutedColor,
                true
            )
        );
        foreach (var task in remaining)
            body.Children.Add(Ui.Text("○  " + task.Text, 12));
        AddCalendarEvents(body);
        panels.ShowPage(PageIds.Calendar, "Hoy", "TU DÍA, DE UN VISTAZO", body);
    }
}
