using Brisa.Core;
using static Brisa.WinUI.MetricTiles;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    (Microsoft.UI.Xaml.FrameworkElement, Action?) BuildSoundTile(Action open) =>
        BuildMetricTile(this, Definition(WidgetIds.Sound), open, MetricShape.Sound, null);

    void RegisterWidgets()
    {
        widgets.Register(WidgetIds.Apps, () =>
            new TileWidget(WidgetIds.Apps, _ => (BuildApps(), null), ShowAppsManager)
        );
        widgets.Register(WidgetIds.Claude, () =>
            new TileWidget(
                WidgetIds.Claude,
                open => BuildUsageTile(WidgetIds.Claude, open),
                () => ShowUsage(WidgetIds.Claude)
            )
        );
        widgets.Register(WidgetIds.Chatgpt, () =>
            new TileWidget(
                WidgetIds.Chatgpt,
                open => BuildUsageTile(WidgetIds.Chatgpt, open),
                () => ShowUsage(WidgetIds.Chatgpt)
            )
        );
        widgets.Register(WidgetIds.AiLimits, () =>
            new TileWidget(WidgetIds.AiLimits, BuildAggregateUsageTile, ShowAggregateUsage)
        );
        widgets.Register(WidgetIds.Weather, () =>
            new TileWidget(WidgetIds.Weather, BuildWeatherTile, ShowWeather)
        );
        widgets.Register(WidgetIds.Music, () =>
            new TileWidget(WidgetIds.Music, BuildMusicTile, ShowMusic)
        );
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
        widgets.Register(WidgetIds.Sound, () =>
            new TileWidget(WidgetIds.Sound, BuildSoundTile, ShowSound)
        );

        widgets.Register(WidgetIds.Notes, () =>
            new TileWidget(WidgetIds.Notes, BuildNotesTile, ShowNotes)
        );
        widgets.Register(WidgetIds.Tasks, () =>
            new TileWidget(WidgetIds.Tasks, BuildTasksTile, ShowTasks)
        );
        widgets.Register(WidgetIds.Focus, () =>
            new TileWidget(WidgetIds.Focus, BuildFocusTile, ShowFocus)
        );
        widgets.Register(WidgetIds.Timer, () =>
            new TileWidget(WidgetIds.Timer, BuildTimerTile, ShowTimer)
        );
        widgets.Register(WidgetIds.Stopwatch, () =>
            new TileWidget(WidgetIds.Stopwatch, BuildStopwatchTile, ShowStopwatch)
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
            ShowCalendar,
            now => SimpleWidget.Clock(settings, now),
            clock: true
        );
        Register(WidgetIds.Date, ShowCalendar, SimpleWidget.Date);
        Register(WidgetIds.DayNumber, ShowCalendar, SimpleWidget.DayNumber);
        Register(
            WidgetIds.DayProgress,
            () => ShowProgress(WidgetIds.DayProgress),
            now => SimpleWidget.Progress(CalendarProgress.Day(now.LocalDateTime), "DEL DÍA"),
            meter: true
        );
        Register(
            WidgetIds.MonthProgress,
            () => ShowProgress(WidgetIds.MonthProgress),
            now => SimpleWidget.Progress(CalendarProgress.Month(now.LocalDateTime), "DEL MES"),
            meter: true
        );
        Register(
            WidgetIds.YearProgress,
            () => ShowProgress(WidgetIds.YearProgress),
            now => SimpleWidget.Progress(CalendarProgress.Year(now.LocalDateTime), "DEL AÑO"),
            meter: true
        );
        Register(WidgetIds.WorldTime, ShowWorldTime, _ =>
            SimpleWidget.WorldTime(settings, WorldNow())
        );
        Register(WidgetIds.Search, ShowSearch, _ => new("", "BUSCAR"), glyph: true);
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
