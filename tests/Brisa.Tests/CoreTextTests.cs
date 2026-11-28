using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class CoreTextTests
{
    [Theory]
    [InlineData(
        SettingsWarning.Unreadable,
        "Los ajustes guardados no se pudieron leer. Se conservará una copia antes de guardar cambios."
    )]
    [InlineData(
        SettingsWarning.RecoveredPrevious,
        "Se recuperó la última copia de tus ajustes. El archivo dañado se conservará antes de guardar."
    )]
    public void Settings_warnings_keep_their_original_Spanish_text(
        SettingsWarning warning,
        string expected
    ) => Assert.Equal(expected, CoreText.SettingsWarning(warning));

    [Theory]
    [InlineData(PageIds.System, "Sistema")]
    [InlineData(PageIds.Tasks, "Tareas")]
    [InlineData(PageIds.Calendar, "Calendario")]
    [InlineData(PageIds.Timer, "Temporizador")]
    [InlineData(PageIds.Stopwatch, "Cronómetro")]
    [InlineData(PageIds.Focus, "Foco")]
    [InlineData(PageIds.Weather, "Tiempo")]
    [InlineData(PageIds.Music, "Reproducción")]
    [InlineData(PageIds.Sound, "Sonido")]
    [InlineData(PageIds.Notes, "Notas")]
    [InlineData(PageIds.Battery, "Batería")]
    [InlineData(PageIds.WorldTime, "Hora mundial")]
    [InlineData(PageIds.Storage, "Almacenamiento")]
    [InlineData(PageIds.Network, "Red")]
    [InlineData(PageIds.Search, "Buscar o abrir")]
    [InlineData(PageIds.RecycleBin, "Papelera")]
    public void Page_titles_keep_their_original_Spanish_text(string id, string expected) =>
        Assert.Equal(expected, CoreText.PageTitle(id, "ignored"));

    static readonly System.Globalization.CultureInfo Spanish =
        System.Globalization.CultureInfo.GetCultureInfo("es-ES");

    [Theory]
    [InlineData(0, "0 elementos")]
    [InlineData(1, "1 elemento")]
    [InlineData(12, "12 elementos")]
    [InlineData(12345, "12.345 elementos")]
    public void Recycle_bin_items_agree_in_number(long items, string expected) =>
        Assert.Equal(expected, CoreText.RecycleItems(items, Spanish));

    [Theory]
    [InlineData(0, "VACÍA")]
    [InlineData(1, "1 ELEM.")]
    [InlineData(999, "999 ELEM.")]
    [InlineData(1234, "1.234 EL.")]
    public void Recycle_bin_caption_says_empty_or_counts_items(long items, string expected) =>
        Assert.Equal(expected, CoreText.RecycleCaption(items, Spanish));

    [Theory]
    [InlineData(0, 0, "Papelera vacía")]
    [InlineData(1, 512, "Papelera, 1 elemento, 512 B")]
    [InlineData(12, 3565158, "Papelera, 12 elementos, 3,4 MB")]
    public void Recycle_bin_description_names_count_and_size(
        long items,
        long bytes,
        string expected
    ) => Assert.Equal(expected, CoreText.RecycleDescription(items, bytes, Spanish));

    [Fact]
    public void Other_pages_keep_the_title_they_were_given() =>
        Assert.Equal("Custom", CoreText.PageTitle(PageIds.Settings, "Custom"));

    [Theory]
    [InlineData("", "Sin título")]
    [InlineData(" \r\n\t\n", "Sin título")]
    [InlineData("\r\nFirst line\rSecond line", "First line")]
    public void Note_titles_keep_the_original_fallback(string text, string expected) =>
        Assert.Equal(expected, CoreText.NoteTitle(text));

    [Fact]
    public void Persisted_quota_identifiers_keep_their_stored_values()
    {
        Assert.Equal(
            ["Sesión", "Semana", "Fable", "Día", "Otra cuota"],
            new[]
            {
                QuotaWindows.Session,
                QuotaWindows.Week,
                QuotaWindows.Fable,
                QuotaWindows.Day,
                QuotaWindows.Unnamed,
            }
        );
        Assert.Equal(
            [
                "Claude Desktop · historial local",
                "Claude Desktop · consulta directa",
                "Claude Code · statusLine",
            ],
            new[]
            {
                QuotaSources.ClaudeDesktopHistory,
                QuotaSources.ClaudeDesktopDirect,
                QuotaSources.ClaudeCodeStatusLine,
            }
        );
    }

    [Fact]
    public void Imported_events_without_a_summary_keep_the_stored_default_title()
    {
        var import = ICalendar.Parse(
            "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:untitled\r\nDTSTART:20261116T090000Z\r\nDTEND:20261116T100000Z\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n"
        );
        Assert.Equal("Evento sin título", import.Events.Single().Title);
    }
}
