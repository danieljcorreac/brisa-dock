#if BRISA_WIDGET_FACTORIES
using Brisa.Core;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    void RegisterWidgets()
    {
        void Add(WidgetDefinition definition, Func<IDockWidget> factory) =>
            widgets.Register(definition.Id, factory);
#else
namespace Brisa.Core;

internal static class WidgetDeclarations
{
    internal static IReadOnlyList<WidgetDefinition> BuildCatalog()
    {
        var definitions = new List<WidgetDefinition>();
        void Add(WidgetDefinition definition) => definitions.Add(definition);
#endif

        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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
        Add(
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

#if !BRISA_WIDGET_FACTORIES
        return definitions.AsReadOnly();
#endif
    }
}
