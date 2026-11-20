#if BRISA_WIDGET_FACTORIES
using Brisa.Core;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    void RegisterWidgets()
    {
        void Add(int order, WidgetDefinition definition, Func<IDockWidget> factory) =>
            widgets.Register(definition.Id, factory);
#else
namespace Brisa.Core;

internal static class WidgetDeclarations
{
    internal static IReadOnlyList<WidgetDefinition> BuildCatalog()
    {
        var definitions = new List<(int Order, WidgetDefinition Definition)>();
        void Add(int order, WidgetDefinition definition) => definitions.Add((order, definition));
#endif

        DeclareApplications(Add);
        DeclareUsage(Add);
        DeclareSystem(Add);
        DeclareMedia(Add);
        DeclareProductivity(Add);
        DeclareCalendar(Add);
        DeclareWeather(Add);

#if !BRISA_WIDGET_FACTORIES
        return Array.AsReadOnly(
            definitions.OrderBy(entry => entry.Order).Select(entry => entry.Definition).ToArray()
        );
#endif
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareApplications(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareApplications(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            10,
            WidgetCatalogResources.Describe(WidgetIds.Apps, "Desktop", "\uE8A5", 220)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new AppsWidget(this)
#endif
        );
        add(
            240,
            WidgetCatalogResources.Describe(WidgetIds.Search, "ApplicationsAndFiles", "\uE721", 62)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.Search,
                    () => localUtilities.ShowSearch(),
                    _ => new("", "BUSCAR"),
                    glyph: true
                )
#endif
        );
        add(
            250,
            WidgetCatalogResources.Describe(
                WidgetIds.RecycleBin,
                "ApplicationsAndFiles",
                "\uE74D",
                72
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new RecycleBinWidget(metrics)
#endif
        );
        add(
            260,
            WidgetCatalogResources.Describe(WidgetIds.Keyboard, "Desktop", "\uE765", 62)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.Keyboard,
                    OpenKeyboard,
                    _ => new("", "TECLADO"),
                    glyph: true
                )
#endif
        );
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareUsage(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareUsage(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            20,
            WidgetCatalogResources.Describe(
                WidgetIds.Claude,
                "ArtificialIntelligence",
                "\uE8D4",
                226
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new ClaudeQuotaWidget(usageFeature)
#endif
        );
        add(
            30,
            WidgetCatalogResources.Describe(
                WidgetIds.Chatgpt,
                "ArtificialIntelligence",
                "\uE99A",
                226
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new CodexQuotaWidget(usageFeature)
#endif
        );
        add(
            130,
            WidgetCatalogResources.Describe(
                WidgetIds.AiLimits,
                "ArtificialIntelligence",
                "\uE99A",
                276
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new AggregateQuotaWidget(usageFeature)
#endif
        );
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareSystem(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareSystem(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            40,
            WidgetCatalogResources.Describe(WidgetIds.System, "Desktop", "\uE9D9", 112)
#if BRISA_WIDGET_FACTORIES
            ,
            () => metrics.CreateSystemWidget()
#endif
        );
        add(
            50,
            WidgetCatalogResources.Describe(WidgetIds.Battery, "Desktop", "\uE83F", 80)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new BatteryWidget(metrics)
#endif
        );
        add(
            220,
            WidgetCatalogResources.Describe(WidgetIds.Storage, "Desktop", "\uEDA2", 110)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new StorageWidget(metrics)
#endif
        );
        add(
            230,
            WidgetCatalogResources.Describe(WidgetIds.Network, "Desktop", "\uE839", 120)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new NetworkWidget(metrics)
#endif
        );
        add(
            270,
            WidgetCatalogResources.Describe(WidgetIds.Cpu, "Desktop", "\uE9D9", 76)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new CpuWidget(metrics)
#endif
        );
        add(
            280,
            WidgetCatalogResources.Describe(WidgetIds.Ram, "Desktop", "\uE950", 76)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new RamWidget(metrics)
#endif
        );
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareMedia(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareMedia(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            60,
            WidgetCatalogResources.Describe(WidgetIds.Sound, "Desktop", "\uE767", 62)
#if BRISA_WIDGET_FACTORIES
            ,
            () => soundFeature
#endif
        );
        add(
            110,
            WidgetCatalogResources.Describe(WidgetIds.Music, "YourDay", "\uE8D6", 164)
#if BRISA_WIDGET_FACTORIES
            ,
            () => mediaFeature
#endif
        );
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareProductivity(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareProductivity(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            80,
            WidgetCatalogResources.Describe(WidgetIds.Tasks, "YourDay", "\uE73A", 80)
#if BRISA_WIDGET_FACTORIES
            ,
            () => tasksFeature
#endif
        );
        add(
            90,
            WidgetCatalogResources.Describe(WidgetIds.Notes, "YourDay", "\uE70B", 66)
#if BRISA_WIDGET_FACTORIES
            ,
            () => notesFeature
#endif
        );
        add(
            100,
            WidgetCatalogResources.Describe(WidgetIds.Focus, "YourDay", "\uE916", 84)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new FocusWidget(sessions)
#endif
        );
        add(
            140,
            WidgetCatalogResources.Describe(WidgetIds.Timer, "YourDay", "\uE916", 92)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new TimerWidget(sessions)
#endif
        );
        add(
            150,
            WidgetCatalogResources.Describe(WidgetIds.Stopwatch, "YourDay", "\uE768", 96)
#if BRISA_WIDGET_FACTORIES
            ,
            () => new StopwatchWidget(sessions)
#endif
        );
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareCalendar(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareCalendar(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            70,
            WidgetCatalogResources.Describe(WidgetIds.Clock, "YourDay", "\uE787", 114)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.Clock,
                    calendarFeature.ShowCalendar,
                    now => SimpleWidget.Clock(settings, now),
                    clock: true
                )
#endif
        );
        add(
            160,
            WidgetCatalogResources.Describe(WidgetIds.DayProgress, "TimeAndClocks", "\uE787", 100)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.DayProgress,
                    () => localUtilities.ShowProgress(WidgetIds.DayProgress),
                    now =>
                        SimpleWidget.Progress(CalendarProgress.Day(now.LocalDateTime), "DEL DÍA"),
                    meter: true
                )
#endif
        );
        add(
            170,
            WidgetCatalogResources.Describe(
                WidgetIds.MonthProgress,
                "TimeAndClocks",
                "\uE787",
                100
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.MonthProgress,
                    () => localUtilities.ShowProgress(WidgetIds.MonthProgress),
                    now =>
                        SimpleWidget.Progress(CalendarProgress.Month(now.LocalDateTime), "DEL MES"),
                    meter: true
                )
#endif
        );
        add(
            180,
            WidgetCatalogResources.Describe(WidgetIds.YearProgress, "TimeAndClocks", "\uE787", 100)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.YearProgress,
                    () => localUtilities.ShowProgress(WidgetIds.YearProgress),
                    now =>
                        SimpleWidget.Progress(CalendarProgress.Year(now.LocalDateTime), "DEL AÑO"),
                    meter: true
                )
#endif
        );
        add(
            190,
            WidgetCatalogResources.Describe(WidgetIds.Date, "TimeAndClocks", "\uE787", 128)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(WidgetIds.Date, calendarFeature.ShowCalendar, SimpleWidget.Date)
#endif
        );
        add(
            200,
            WidgetCatalogResources.Describe(WidgetIds.DayNumber, "TimeAndClocks", "\uE787", 72)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.DayNumber,
                    calendarFeature.ShowCalendar,
                    SimpleWidget.DayNumber
                )
#endif
        );
        add(
            210,
            WidgetCatalogResources.Describe(WidgetIds.WorldTime, "TimeAndClocks", "\uE774", 120)
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(
                    WidgetIds.WorldTime,
                    () => localUtilities.ShowWorldTime(),
                    _ => SimpleWidget.WorldTime(settings, localUtilities.WorldNow())
                )
#endif
        );
    }

#if BRISA_WIDGET_FACTORIES
    void DeclareWeather(Action<int, WidgetDefinition, Func<IDockWidget>> add)
#else
    static void DeclareWeather(Action<int, WidgetDefinition> add)
#endif
    {
        add(
            120,
            WidgetCatalogResources.Describe(WidgetIds.Weather, "YourDay", "\uE753", 96)
#if BRISA_WIDGET_FACTORIES
            ,
            () => weatherFeature
#endif
        );
    }
}
