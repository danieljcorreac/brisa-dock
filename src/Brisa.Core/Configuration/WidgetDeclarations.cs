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
            new(
                WidgetIds.Apps,
                "Aplicaciones",
                "Escritorio",
                "Accesos a aplicaciones, archivos y carpetas, y tus ventanas abiertas.",
                "\uE8A5",
                220
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new AppsWidget(this)
#endif
        );
        add(
            240,
            new(
                WidgetIds.Search,
                "Buscar",
                "Aplicaciones y archivos",
                "Busca en la web o abre una ruta de carpeta.",
                "\uE721",
                62
            )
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
            new(
                WidgetIds.RecycleBin,
                "Papelera",
                "Aplicaciones y archivos",
                "Elementos y tamaño de la papelera de Windows.",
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
            new(
                WidgetIds.Keyboard,
                "Teclado en pantalla",
                "Escritorio",
                "Abre o cierra el teclado en pantalla de Windows.",
                "\uE765",
                62
            )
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
            new(
                WidgetIds.Claude,
                "Claude",
                "Inteligencia artificial",
                "Cuota del plan desde Claude Desktop o Claude Code.",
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
            new(
                WidgetIds.Chatgpt,
                "ChatGPT · Codex",
                "Inteligencia artificial",
                "Límites del plan a través del conector oficial de Codex.",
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
            new(
                WidgetIds.AiLimits,
                "Límites de IA",
                "Inteligencia artificial",
                "Claude y Codex juntos, con cuota y reinicios.",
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
            new(
                WidgetIds.System,
                "Sistema",
                "Escritorio",
                "CPU y memoria de tu PC, en tiempo real.",
                "\uE9D9",
                112
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => metrics.CreateSystemWidget()
#endif
        );
        add(
            50,
            new(
                WidgetIds.Battery,
                "Batería",
                "Escritorio",
                "Carga y alimentación del equipo.",
                "\uE83F",
                80
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new BatteryWidget(metrics)
#endif
        );
        add(
            220,
            new(
                WidgetIds.Storage,
                "Almacenamiento",
                "Escritorio",
                "Espacio libre y ocupado de la unidad elegida.",
                "\uEDA2",
                110
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new StorageWidget(metrics)
#endif
        );
        add(
            230,
            new(
                WidgetIds.Network,
                "Red",
                "Escritorio",
                "Descarga y subida agregadas de interfaces activas.",
                "\uE839",
                120
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new NetworkWidget(metrics)
#endif
        );
        add(
            270,
            new(
                WidgetIds.Cpu,
                "CPU",
                "Escritorio",
                "Carga de CPU con indicador circular.",
                "\uE9D9",
                76
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new CpuWidget(metrics)
#endif
        );
        add(
            280,
            new(
                WidgetIds.Ram,
                "RAM",
                "Escritorio",
                "Memoria en uso con indicador circular.",
                "\uE950",
                76
            )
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
            new(
                WidgetIds.Sound,
                "Sonido",
                "Escritorio",
                "Volumen y silencio del dispositivo de salida.",
                "\uE767",
                62
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => soundFeature
#endif
        );
        add(
            110,
            new(
                WidgetIds.Music,
                "Reproducción",
                "Tu día",
                "Título y controles de la sesión multimedia de Windows.",
                "\uE8D6",
                164
            )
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
            new(
                WidgetIds.Tasks,
                "Tareas",
                "Tu día",
                "Anota lo pendiente y márcalo al terminar.",
                "\uE73A",
                80
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => tasksFeature
#endif
        );
        add(
            90,
            new(
                WidgetIds.Notes,
                "Notas",
                "Tu día",
                "Una nota rápida que se guarda en este equipo.",
                "\uE70B",
                66
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => notesFeature
#endif
        );
        add(
            100,
            new(
                WidgetIds.Focus,
                "Foco",
                "Tu día",
                "Temporizador de 25 minutos, con pausa y reinicio.",
                "\uE916",
                84
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new FocusWidget(sessions)
#endif
        );
        add(
            140,
            new(
                WidgetIds.Timer,
                "Temporizador",
                "Tu día",
                "Horas, minutos y segundos, pausa y duraciones favoritas.",
                "\uE916",
                92
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => new TimerWidget(sessions)
#endif
        );
        add(
            150,
            new(
                WidgetIds.Stopwatch,
                "Cronómetro",
                "Tu día",
                "Tiempo transcurrido y vueltas.",
                "\uE768",
                96
            )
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
            new(
                WidgetIds.Clock,
                "Hoy",
                "Tu día",
                "Hora, fecha y calendario mensual.",
                "\uE787",
                114
            )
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
            new(
                WidgetIds.DayProgress,
                "Progreso del día",
                "Tiempo y relojes",
                "El día transcurrido, con porcentaje y barra.",
                "\uE787",
                100
            )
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
            new(
                WidgetIds.MonthProgress,
                "Progreso del mes",
                "Tiempo y relojes",
                "El mes transcurrido, incluidos días y horas.",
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
            new(
                WidgetIds.YearProgress,
                "Progreso del año",
                "Tiempo y relojes",
                "El año transcurrido, respetando años bisiestos.",
                "\uE787",
                100
            )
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
            new(
                WidgetIds.Date,
                "Fecha",
                "Tiempo y relojes",
                "Fecha completa y acceso al calendario.",
                "\uE787",
                128
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () =>
                CreateSimpleWidget(WidgetIds.Date, calendarFeature.ShowCalendar, SimpleWidget.Date)
#endif
        );
        add(
            200,
            new(
                WidgetIds.DayNumber,
                "Día del mes",
                "Tiempo y relojes",
                "El día como una pequeña hoja de calendario.",
                "\uE787",
                72
            )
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
            new(
                WidgetIds.WorldTime,
                "Hora mundial",
                "Tiempo y relojes",
                "Una zona horaria elegida, con su diferencia horaria.",
                "\uE774",
                120
            )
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
            new(
                WidgetIds.Weather,
                "Tiempo",
                "Tu día",
                "Temperatura y previsión del día en la ciudad que elijas.",
                "\uE753",
                96
            )
#if BRISA_WIDGET_FACTORIES
            ,
            () => weatherFeature
#endif
        );
    }
}
