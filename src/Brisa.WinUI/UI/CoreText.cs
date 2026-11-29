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

    // Display-only fallback: it is never written to a note or to the legacy note field.
    public static string NoteTitle(string text, int maxLength = NoteText.TitleLength) =>
        NoteText.Title(text, maxLength) is { Length: > 0 } title ? title : "Sin título";

    /// <summary>
    /// A task reminder for its row: "Hoy · 14:30", "Mañana · 9:05 AM", "3 dic · 09:00", or how
    /// long ago it fell due: "Vencida · 5 min", "Vencida · 2 h", "Vencida · 3 d".
    /// </summary>
    public static string TaskReminder(
        DateTimeOffset at,
        DateTimeOffset now,
        bool twelveHour,
        System.Globalization.CultureInfo culture
    )
    {
        if (at <= now)
        {
            var late = now - at;
            return "Vencida · "
                + (
                    late < TimeSpan.FromHours(1) ? $"{Math.Max(1, (int)late.TotalMinutes)} min"
                    : late < TimeSpan.FromDays(1) ? $"{(int)late.TotalHours} h"
                    : $"{(int)late.TotalDays} d"
                );
        }
        var local = at.ToOffset(now.Offset);
        int days = (local.Date - now.Date).Days;
        string day =
            days == 0 ? "Hoy"
            : days == 1 ? "Mañana"
            : local
                .ToString(local.Year == now.Year ? "d MMM" : "d MMM yyyy", culture)
                .Replace(".", "");
        return day + " · " + ClockFormat.Time(local, twelveHour, seconds: false);
    }

    /// <summary>Tile help text: "2 de 5 completadas, 1 vencida, próximo aviso hoy a las 14:30".</summary>
    public static string TaskSummaryText(
        TaskSummary summary,
        DateTimeOffset now,
        bool twelveHour,
        System.Globalization.CultureInfo culture
    )
    {
        if (summary.Active == 0)
            return "Sin tareas";
        var parts = new List<string> { $"{summary.Done} de {summary.Active} completadas" };
        if (summary.Overdue > 0)
            parts.Add(summary.Overdue == 1 ? "1 vencida" : $"{summary.Overdue} vencidas");
        if (summary.NextReminder is { } next)
            parts.Add(
                "próximo aviso "
                    + TaskReminder(next, now, twelveHour, culture)
                        .Replace(" · ", " a las ")
                        .ToLower(culture)
            );
        return string.Join(", ", parts);
    }

    /// <summary>How long ago something changed: "ahora", "hace 5 min", "hace 2 h", "ayer", "hace 3 días", "12 nov".</summary>
    public static string Age(
        DateTimeOffset at,
        DateTimeOffset now,
        System.Globalization.CultureInfo culture
    )
    {
        var span = now - at;
        if (span < TimeSpan.FromMinutes(1))
            return "ahora";
        if (span < TimeSpan.FromHours(1))
            return $"hace {(int)span.TotalMinutes} min";
        int days = (now.Date - at.ToOffset(now.Offset).Date).Days;
        if (days == 0)
            return $"hace {(int)span.TotalHours} h";
        if (days == 1)
            return "ayer";
        if (days < 7)
            return $"hace {days} días";
        return at.ToOffset(now.Offset).ToString("d MMM", culture).TrimEnd('.');
    }

    /// <summary>
    /// Accessible name of a note row: "Ideas para la revisión, modificada hace 2 h",
    /// "…, modificada ayer", "…, modificada el 12 nov".
    /// </summary>
    public static string NoteRowName(
        string text,
        DateTimeOffset updated,
        DateTimeOffset now,
        System.Globalization.CultureInfo culture
    )
    {
        string age = Age(updated, now, culture);
        return NoteTitle(text)
            + ", modificada "
            + (age.Length > 0 && char.IsDigit(age[0]) ? "el " + age : age);
    }

    /// <summary>"1 elemento", "12 elementos", "1.234 elementos".</summary>
    public static string RecycleItems(long items, System.Globalization.CultureInfo culture) =>
        items.ToString("N0", culture) + (items == 1 ? " elemento" : " elementos");

    /// <summary>
    /// Recycle bin tile caption: "VACÍA", "12 ELEM." or, from a thousand items on, the count
    /// with a shorter unit ("1.234 EL.") so it fits the tile.
    /// </summary>
    public static string RecycleCaption(long items, System.Globalization.CultureInfo culture) =>
        items <= 0 ? "VACÍA"
        : items < 1000 ? items.ToString(culture) + " ELEM."
        : items.ToString("N0", culture) + " EL.";

    /// <summary>Recycle bin tile help text: "Papelera vacía" or "Papelera, 12 elementos, 3,4 MB".</summary>
    public static string RecycleDescription(
        long items,
        long bytes,
        System.Globalization.CultureInfo culture
    ) =>
        items <= 0
            ? "Papelera vacía"
            : $"Papelera, {RecycleItems(items, culture)}, {ByteFormat.Size(bytes, culture)}";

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
            PageIds.Search => "Buscar o abrir",
            PageIds.RecycleBin => "Papelera",
            _ => title,
        };
}
