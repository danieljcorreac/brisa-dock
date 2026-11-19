using System.Collections.Frozen;

namespace Brisa.Core;

public record WidgetDefinition(
    string Id,
    string Name,
    string Category,
    string Description,
    string Glyph,
    double Width
);

public static class WidgetCatalog
{
    public static IReadOnlyList<WidgetDefinition> All { get; } =
        Array.AsReadOnly<WidgetDefinition>([
            new(
                WidgetIds.Apps,
                "Aplicaciones",
                "Escritorio",
                "Accesos a aplicaciones, archivos y carpetas, y tus ventanas abiertas.",
                "\uE8A5",
                220
            ),
            new(
                WidgetIds.Claude,
                "Claude",
                "Inteligencia artificial",
                "Cuota del plan desde Claude Desktop o Claude Code.",
                "\uE8D4",
                226
            ),
            new(
                WidgetIds.Chatgpt,
                "ChatGPT · Codex",
                "Inteligencia artificial",
                "Límites del plan a través del conector oficial de Codex.",
                "\uE99A",
                226
            ),
            new(
                WidgetIds.System,
                "Sistema",
                "Escritorio",
                "CPU y memoria de tu PC, en tiempo real.",
                "\uE9D9",
                112
            ),
            new(
                WidgetIds.Battery,
                "Batería",
                "Escritorio",
                "Carga y alimentación del equipo.",
                "\uE83F",
                80
            ),
            new(
                WidgetIds.Sound,
                "Sonido",
                "Escritorio",
                "Volumen y silencio del dispositivo de salida.",
                "\uE767",
                62
            ),
            new(
                WidgetIds.Clock,
                "Hoy",
                "Tu día",
                "Hora, fecha y calendario mensual.",
                "\uE787",
                114
            ),
            new(
                WidgetIds.Tasks,
                "Tareas",
                "Tu día",
                "Anota lo pendiente y márcalo al terminar.",
                "\uE73A",
                80
            ),
            new(
                WidgetIds.Notes,
                "Notas",
                "Tu día",
                "Una nota rápida que se guarda en este equipo.",
                "\uE70B",
                66
            ),
            new(
                WidgetIds.Focus,
                "Foco",
                "Tu día",
                "Temporizador de 25 minutos, con pausa y reinicio.",
                "\uE916",
                84
            ),
            new(
                WidgetIds.Music,
                "Reproducción",
                "Tu día",
                "Título y controles de la sesión multimedia de Windows.",
                "\uE8D6",
                164
            ),
            new(
                WidgetIds.Weather,
                "Tiempo",
                "Tu día",
                "Temperatura y previsión del día en la ciudad que elijas.",
                "\uE753",
                96
            ),
            new(
                WidgetIds.AiLimits,
                "Límites de IA",
                "Inteligencia artificial",
                "Claude y Codex juntos, con cuota y reinicios.",
                "\uE99A",
                276
            ),
            new(
                WidgetIds.Timer,
                "Temporizador",
                "Tu día",
                "Horas, minutos y segundos, pausa y duraciones favoritas.",
                "\uE916",
                92
            ),
            new(
                WidgetIds.Stopwatch,
                "Cronómetro",
                "Tu día",
                "Tiempo transcurrido y vueltas.",
                "\uE768",
                96
            ),
            new(
                WidgetIds.DayProgress,
                "Progreso del día",
                "Tiempo y relojes",
                "El día transcurrido, con porcentaje y barra.",
                "\uE787",
                100
            ),
            new(
                WidgetIds.MonthProgress,
                "Progreso del mes",
                "Tiempo y relojes",
                "El mes transcurrido, incluidos días y horas.",
                "\uE787",
                100
            ),
            new(
                WidgetIds.YearProgress,
                "Progreso del año",
                "Tiempo y relojes",
                "El año transcurrido, respetando años bisiestos.",
                "\uE787",
                100
            ),
            new(
                WidgetIds.Date,
                "Fecha",
                "Tiempo y relojes",
                "Fecha completa y acceso al calendario.",
                "\uE787",
                128
            ),
            new(
                WidgetIds.DayNumber,
                "Día del mes",
                "Tiempo y relojes",
                "El día como una pequeña hoja de calendario.",
                "\uE787",
                72
            ),
            new(
                WidgetIds.WorldTime,
                "Hora mundial",
                "Tiempo y relojes",
                "Una zona horaria elegida, con su diferencia horaria.",
                "\uE774",
                120
            ),
            new(
                WidgetIds.Storage,
                "Almacenamiento",
                "Escritorio",
                "Espacio libre y ocupado de la unidad elegida.",
                "\uEDA2",
                110
            ),
            new(
                WidgetIds.Network,
                "Red",
                "Escritorio",
                "Descarga y subida agregadas de interfaces activas.",
                "\uE839",
                120
            ),
            new(
                WidgetIds.Search,
                "Buscar",
                "Aplicaciones y archivos",
                "Busca en la web o abre una ruta de carpeta.",
                "\uE721",
                62
            ),
            new(
                WidgetIds.RecycleBin,
                "Papelera",
                "Aplicaciones y archivos",
                "Elementos y tamaño de la papelera de Windows.",
                "\uE74D",
                72
            ),
            new(
                WidgetIds.Keyboard,
                "Teclado en pantalla",
                "Escritorio",
                "Abre o cierra el teclado en pantalla de Windows.",
                "\uE765",
                62
            ),
            new(
                WidgetIds.Cpu,
                "CPU",
                "Escritorio",
                "Carga de CPU con indicador circular.",
                "\uE9D9",
                76
            ),
            new(
                WidgetIds.Ram,
                "RAM",
                "Escritorio",
                "Memoria en uso con indicador circular.",
                "\uE950",
                76
            ),
        ]);

    static readonly FrozenDictionary<string, WidgetDefinition> byId = All.ToFrozenDictionary(
        widget => widget.Id,
        StringComparer.Ordinal
    );

    public static WidgetDefinition? Find(string? id) =>
        id != null && byId.TryGetValue(id, out var widget) ? widget : null;
}
