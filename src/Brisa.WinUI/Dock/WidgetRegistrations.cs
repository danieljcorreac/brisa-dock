using Brisa.Core;
using static Brisa.WinUI.MetricTiles;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    void RegisterWidgets()
    {
        widgets.Register(WidgetIds.Apps, () => new AppsWidget(this));
        widgets.Register(WidgetIds.Claude, () => new ClaudeQuotaWidget(usageFeature));
        widgets.Register(WidgetIds.Chatgpt, () => new CodexQuotaWidget(usageFeature));
        widgets.Register(WidgetIds.AiLimits, () => new AggregateQuotaWidget(usageFeature));
        widgets.Register(WidgetIds.Weather, () => weatherFeature);
        widgets.Register(WidgetIds.Music, () => mediaFeature);
        widgets.Register(WidgetIds.System, () => metrics.CreateSystemWidget());

        widgets.Register(WidgetIds.Cpu, () => new CpuWidget(metrics));
        widgets.Register(WidgetIds.Ram, () => new RamWidget(metrics));
        widgets.Register(WidgetIds.Battery, () => new BatteryWidget(metrics));
        widgets.Register(WidgetIds.Storage, () => new StorageWidget(metrics));
        widgets.Register(WidgetIds.Network, () => new NetworkWidget(metrics));
        widgets.Register(WidgetIds.RecycleBin, () => new RecycleBinWidget(metrics));
        widgets.Register(WidgetIds.Sound, () => soundFeature);

        widgets.Register(WidgetIds.Notes, () => notesFeature);
        widgets.Register(WidgetIds.Tasks, () => tasksFeature);
        widgets.Register(WidgetIds.Focus, () => new FocusWidget(sessions));
        widgets.Register(WidgetIds.Timer, () => new TimerWidget(sessions));
        widgets.Register(WidgetIds.Stopwatch, () => new StopwatchWidget(sessions));

        void Register(
            string id,
            Action open,
            Func<DateTimeOffset, SimpleWidget.Face> read,
            bool glyph = false,
            bool meter = false,
            bool clock = false
        ) =>
            widgets.Register(id, () =>
                new SimpleWidget(
                    this,
                    WidgetCatalog.Find(id)
                        ?? throw new InvalidOperationException($"Unknown widget '{id}'."),
                    open,
                    read,
                    glyph,
                    meter,
                    clock
                )
            );

        Register(
            WidgetIds.Clock,
            calendarFeature.ShowCalendar,
            now => SimpleWidget.Clock(settings, now),
            clock: true
        );
        Register(WidgetIds.Date, calendarFeature.ShowCalendar, SimpleWidget.Date);
        Register(WidgetIds.DayNumber, calendarFeature.ShowCalendar, SimpleWidget.DayNumber);
        Register(
            WidgetIds.DayProgress,
            () => localUtilities.ShowProgress(WidgetIds.DayProgress),
            now => SimpleWidget.Progress(CalendarProgress.Day(now.LocalDateTime), "DEL DÍA"),
            meter: true
        );
        Register(
            WidgetIds.MonthProgress,
            () => localUtilities.ShowProgress(WidgetIds.MonthProgress),
            now => SimpleWidget.Progress(CalendarProgress.Month(now.LocalDateTime), "DEL MES"),
            meter: true
        );
        Register(
            WidgetIds.YearProgress,
            () => localUtilities.ShowProgress(WidgetIds.YearProgress),
            now => SimpleWidget.Progress(CalendarProgress.Year(now.LocalDateTime), "DEL AÑO"),
            meter: true
        );
        Register(
            WidgetIds.WorldTime,
            () => localUtilities.ShowWorldTime(),
            _ => SimpleWidget.WorldTime(settings, localUtilities.WorldNow())
        );
        Register(
            WidgetIds.Search,
            () => localUtilities.ShowSearch(),
            _ => new("", "BUSCAR"),
            glyph: true
        );
        Register(WidgetIds.Keyboard, OpenKeyboard, _ => new("", "TECLADO"), glyph: true);
    }

    void OpenKeyboard()
    {
        try
        {
            DesktopUtilities.Keyboard();
        }
        catch
        {
            ShowMessage("Teclado", "Windows no ha permitido abrir el teclado en pantalla.");
        }
    }
}
