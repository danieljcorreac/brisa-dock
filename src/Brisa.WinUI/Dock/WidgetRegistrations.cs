using Brisa.Core;
using static Brisa.WinUI.MetricTiles;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    void RegisterWidgets()
    {
        widgets.Register(WidgetIds.Apps, () =>
            new TileWidget(WidgetIds.Apps, _ => (BuildApps(), null), ShowAppsManager)
        );
        widgets.Register(WidgetIds.Claude, () =>
            new TileWidget(
                WidgetIds.Claude,
                open => usageFeature.BuildUsageTile(WidgetIds.Claude, open),
                () => usageFeature.ShowUsage(WidgetIds.Claude)
            )
        );
        widgets.Register(WidgetIds.Chatgpt, () =>
            new TileWidget(
                WidgetIds.Chatgpt,
                open => usageFeature.BuildUsageTile(WidgetIds.Chatgpt, open),
                () => usageFeature.ShowUsage(WidgetIds.Chatgpt)
            )
        );
        widgets.Register(WidgetIds.AiLimits, () =>
            new TileWidget(
                WidgetIds.AiLimits,
                usageFeature.BuildAggregateUsageTile,
                usageFeature.ShowAggregateUsage
            )
        );
        widgets.Register(WidgetIds.Weather, () => weatherFeature);
        widgets.Register(WidgetIds.Music, () => mediaFeature);
        widgets.Register(WidgetIds.System, () => new SystemWidget(this, stats, metrics.ShowSystem));

        widgets.Register(WidgetIds.Cpu, () =>
            new TileWidget(WidgetIds.Cpu, metrics.BuildCpuTile, metrics.ShowSystem)
        );
        widgets.Register(WidgetIds.Ram, () =>
            new TileWidget(WidgetIds.Ram, metrics.BuildRamTile, metrics.ShowSystem)
        );
        widgets.Register(WidgetIds.Battery, () =>
            new TileWidget(WidgetIds.Battery, metrics.BuildBatteryTile, metrics.ShowBattery)
        );
        widgets.Register(WidgetIds.Storage, () =>
            new TileWidget(WidgetIds.Storage, metrics.BuildStorageTile, metrics.ShowStorage)
        );
        widgets.Register(WidgetIds.Network, () =>
            new TileWidget(WidgetIds.Network, metrics.BuildNetworkTile, metrics.ShowNetwork)
        );
        widgets.Register(WidgetIds.RecycleBin, () =>
            new TileWidget(
                WidgetIds.RecycleBin,
                metrics.BuildRecycleBinTile,
                metrics.ShowRecycleBin
            )
        );
        widgets.Register(WidgetIds.Sound, () => soundFeature);

        widgets.Register(WidgetIds.Notes, () => notesFeature);
        widgets.Register(WidgetIds.Tasks, () => tasksFeature);
        widgets.Register(WidgetIds.Focus, () =>
            new TileWidget(WidgetIds.Focus, sessions.BuildFocusTile, sessions.ShowFocus)
        );
        widgets.Register(WidgetIds.Timer, () =>
            new TileWidget(WidgetIds.Timer, sessions.BuildTimerTile, sessions.ShowTimer)
        );
        widgets.Register(WidgetIds.Stopwatch, () =>
            new TileWidget(WidgetIds.Stopwatch, sessions.BuildStopwatchTile, sessions.ShowStopwatch)
        );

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
        Register(WidgetIds.WorldTime, localUtilities.ShowWorldTime, _ =>
            SimpleWidget.WorldTime(settings, localUtilities.WorldNow())
        );
        Register(WidgetIds.Search, localUtilities.ShowSearch, _ => new("", "BUSCAR"), glyph: true);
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
