using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>Spanish user-facing text for values that Core reports as codes or empty results.</summary>
internal static class CoreText
{
    public static string SettingsWarning(SettingsWarning warning) =>
        warning switch
        {
            Brisa.Core.SettingsWarning.Unreadable =>
                "Los ajustes guardados no se pudieron leer. Se conservará una copia antes de guardar cambios.",
            Brisa.Core.SettingsWarning.RecoveredPrevious =>
                "Se recuperó la última copia de tus ajustes. El archivo dañado se conservará antes de guardar.",
            _ => throw new ArgumentOutOfRangeException(nameof(warning)),
        };

    public static string NoteTitle(string text) =>
        NoteText.Title(text) is { Length: > 0 } title ? title : "Sin titulo";

    public static string PageTitle(string id, string title) =>
        id switch
        {
            PageIds.System => "Sistema",
            PageIds.Tasks => "Tareas",
            PageIds.Calendar => "Calendario",
            PageIds.Timer => "Temporizador",
            PageIds.Stopwatch => "Cronómetro",
            PageIds.Focus => "Foco",
            PageIds.Weather => "Tiempo",
            PageIds.Music => "Reproducción",
            PageIds.Sound => "Sonido",
            PageIds.Notes => "Notas",
            PageIds.Battery => "Batería",
            PageIds.WorldTime => "Hora mundial",
            PageIds.Storage => "Almacenamiento",
            PageIds.Network => "Red",
            PageIds.Search => "Buscar",
            PageIds.RecycleBin => "Papelera",
            _ => title,
        };
}
