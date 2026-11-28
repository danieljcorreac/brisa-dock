using System.Diagnostics;
using System.Globalization;
using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Path = System.IO.Path;

namespace Brisa.WinUI;

internal sealed class LocalUtilitiesFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockWindow windowServices,
    TimeProvider timeSource
)
{
    DockSettings settings => preferences.Settings;

    public void ShowProgress(string id)
    {
        var body = Ui.Stack(16);
        var content = Ui.Stack(10);
        var value = Ui.Text("", 48, bold: true);
        value.TextAlignment = TextAlignment.Center;
        content.Children.Add(value);
        var meter = new QuotaMeter(0, 7, Ui.MetricAccent);
        content.Children.Add(meter);
        var detail = Ui.Text("", 12, Ui.MutedColor);
        detail.TextAlignment = TextAlignment.Center;
        content.Children.Add(detail);
        body.Children.Add(Ui.Card(content));
        body.Children.Add(
            Ui.Text(
                "Tiempo transcurrido según la fecha y hora local del equipo. La lectura se actualiza mientras este panel está abierto.",
                12,
                Ui.MutedColor
            )
        );
        void Update()
        {
            var now = timeSource.GetLocalNow().DateTime;
            double percent =
                id == WidgetIds.DayProgress ? CalendarProgress.Day(now)
                : id == WidgetIds.MonthProgress ? CalendarProgress.Month(now)
                : CalendarProgress.Year(now);
            value.Text = $"{percent:0.00}%";
            meter.Set(percent, Ui.MetricAccent);
            detail.Text =
                id == WidgetIds.DayProgress
                    ? now.ToString("dddd d MMMM · HH:mm", CultureInfo.GetCultureInfo("es-ES"))
                : id == WidgetIds.MonthProgress
                    ? $"Día {now.Day} de {DateTime.DaysInMonth(now.Year, now.Month)} · {now:MMMM yyyy}"
                : $"Día {now.DayOfYear} de {(DateTime.IsLeapYear(now.Year) ? 366 : 365)} · {now.Year}";
        }
        Update();
        panels.ShowPage(
            id,
            id == WidgetIds.DayProgress ? "Tu día"
                : id == WidgetIds.MonthProgress ? "Tu mes"
                : "Tu año",
            "PROGRESO · EN DIRECTO",
            body
        );
        panels.SetLivePanelUpdate(Update);
    }

    public DateTimeOffset WorldNow()
    {
        try
        {
            return TimeZoneInfo.ConvertTime(
                timeSource.GetLocalNow(),
                TimeZoneInfo.FindSystemTimeZoneById(settings.WorldTimeZone)
            );
        }
        catch (TimeZoneNotFoundException)
        {
            return timeSource.GetUtcNow();
        }
    }

    string TimeZoneLabel()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById(settings.WorldTimeZone).StandardName;
        }
        catch (TimeZoneNotFoundException)
        {
            return "UTC";
        }
    }

    public void ShowWorldTime()
    {
        var body = Ui.Stack(12);
        var clock = Ui.Stack(8);
        var time = Ui.Text("", 46, bold: true);
        time.TextAlignment = TextAlignment.Center;
        var date = Ui.Text("", 14, Ui.MutedColor);
        date.TextAlignment = TextAlignment.Center;
        clock.Children.Add(time);
        clock.Children.Add(date);
        body.Children.Add(Ui.Card(clock));
        var offset = Ui.Text("", 12, Ui.MutedColor);
        body.Children.Add(offset);
        void Update()
        {
            var world = WorldNow();
            time.Text = world.ToString(
                settings.Clock12Hour
                    ? (settings.ClockSeconds ? "hh:mm:ss tt" : "hh:mm tt")
                    : (settings.ClockSeconds ? "HH:mm:ss" : "HH:mm")
            );
            date.Text = world.ToString("dddd d MMMM", CultureInfo.GetCultureInfo("es-ES"));
            var difference = world.Offset - timeSource.GetLocalNow().Offset;
            offset.Text =
                $"UTC{(world.Offset < TimeSpan.Zero ? "−" : "+")}{world.Offset.Duration():hh\\:mm} · {(difference.TotalHours >= 0 ? "+" : "")}{difference.TotalHours:0.##} h respecto a tu hora";
        }
        Update();
        var zones = TimeZoneInfo.GetSystemTimeZones();
        var select = new ComboBox
        {
            Header = "Zona horaria",
            ItemsSource = zones,
            DisplayMemberPath = "DisplayName",
            HorizontalAlignment = HorizontalAlignment.Stretch,
            MaxDropDownHeight = 280,
        };
        select.SelectedItem = zones.FirstOrDefault(t => t.Id == settings.WorldTimeZone);
        select.SelectionChanged += (_, _) =>
        {
            if (select.SelectedItem is TimeZoneInfo zone)
            {
                settings.WorldTimeZone = zone.Id;
                preferences.Save();
                Update();
            }
        };
        body.Children.Add(select);
        panels.ShowPage(PageIds.WorldTime, "En otra parte", "HORA MUNDIAL · EN DIRECTO", body);
        panels.SetLivePanelUpdate(Update);
    }

    public void ShowSearch()
    {
        var body = Ui.Stack(12);
        var input = new TextBox
        {
            PlaceholderText = "Busca en la web o escribe una carpeta",
            CornerRadius = new CornerRadius(12),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
            input,
            "Buscar en la web o abrir carpeta"
        );
        body.Children.Add(input);
        void Open()
        {
            var query = input.Text.Trim();
            if (query.Length == 0)
                return;
            if (Directory.Exists(query))
                windowServices.Launch(Path.GetFullPath(query));
            else
                windowServices.Launch(
                    "https://www.bing.com/search?q=" + Uri.EscapeDataString(query)
                );
        }
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
                Open();
        };
        body.Children.Add(Ui.Button("Buscar / abrir", "Buscar o abrir carpeta", Open, true));
        body.Children.Add(
            Ui.Text("Las búsquedas web se abren en el navegador predeterminado.", 12, Ui.MutedColor)
        );
        panels.ShowPage(PageIds.Search, "Encuentra algo", "BÚSQUEDA", body);
    }
}
