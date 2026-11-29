using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageTextTests
{
    // Thursday 3 December 2026, 16:30 local.
    static readonly DateTimeOffset Now = new(2026, 12, 3, 16, 30, 0, TimeSpan.FromHours(1));

    static UsageSnapshot Reading(
        ConnectionState state,
        DateTimeOffset? updated,
        params QuotaWindow[] windows
    ) => new(WidgetIds.Claude, state, "", "fixture", updated, windows);

    static readonly QuotaWindow Session = new(QuotaWindows.Session, 67, Now.AddMinutes(130), 300);
    static readonly QuotaWindow Week = new(QuotaWindows.Week, 92, Now.AddDays(3), 10080);

    [Theory]
    [InlineData(QuotaWindows.Session, 300, "5 h")]
    [InlineData(QuotaWindows.Session, null, "5 h")]
    [InlineData("5 h", 300, "5 h")]
    [InlineData(QuotaWindows.Week, 10080, "Semana")]
    [InlineData("Opus", 10080, "Semana")]
    [InlineData(QuotaWindows.Fable, 10080, "Fable")]
    [InlineData(QuotaWindows.Day, 1440, "Día")]
    [InlineData("2 h", 120, "2 h")]
    public void Short_labels_map_only_the_display(string label, int? minutes, string expected) =>
        Assert.Equal(expected, UsageText.ShortLabel(new QuotaWindow(label, 1, null, minutes)));

    [Theory]
    [InlineData(QuotaWindows.Session, "5 h")]
    [InlineData(QuotaWindows.Week, "Semana")]
    [InlineData("5 h", "5 h")]
    [InlineData(QuotaWindows.Day, "Día")]
    public void Stored_history_labels_use_the_same_display(string label, string expected) =>
        Assert.Equal(expected, UsageText.ShortLabel(label));

    [Theory]
    [InlineData(130, "en 2 h 10 min")]
    [InlineData(120, "en 2 h")]
    [InlineData(25, "en 25 min")]
    [InlineData(1440, "en 1 d")]
    [InlineData(28 * 60, "en 1 d 4 h")]
    [InlineData(3 * 1440 + 30, "en 3 d")]
    public void Relative_reset_text(int minutes, string expected) =>
        Assert.Equal(
            expected,
            UsageText.Relative(
                QuotaDisplay
                    .Countdown(Session with { ResetsAt = Now.AddMinutes(minutes) }, Now)!
                    .Value
            )
        );

    [Theory]
    [InlineData(130, "hoy 18:40")]
    [InlineData(15 * 60 + 15, "mañana 07:45")]
    [InlineData(1440, "mañana 16:30")]
    [InlineData(2 * 1440, "sáb 5 dic, 16:30")]
    [InlineData(3 * 1440, "dom 6 dic, 16:30")]
    public void Absolute_reset_text(int minutes, string expected) =>
        Assert.Equal(
            expected,
            UsageText.Absolute(
                QuotaDisplay
                    .Countdown(Session with { ResetsAt = Now.AddMinutes(minutes) }, Now)!
                    .Value
            )
        );

    [Fact]
    public void Reset_line_joins_relative_and_absolute() =>
        Assert.Equal("Se restablece en 2 h 10 min · hoy 18:40", UsageText.Reset(Session, Now));

    [Fact]
    public void Reset_line_of_an_expired_window() =>
        Assert.Equal(
            "Esta ventana ya venció. Actualiza para conocer la cuota.",
            UsageText.Reset(Session with { ResetsAt = Now.AddMinutes(-1) }, Now)
        );

    [Fact]
    public void Reset_line_without_a_reset() =>
        Assert.Equal(
            "Reinicio no facilitado por el proveedor",
            UsageText.Reset(Session with { ResetsAt = null }, Now)
        );

    [Theory]
    [InlineData(0, "hace un momento")]
    [InlineData(18, "hace 18 min")]
    [InlineData(150, "hace 2 h")]
    [InlineData(3 * 1440, "hace 3 d")]
    public void Age_text(int minutes, string expected) =>
        Assert.Equal(expected, UsageText.Age(minutes));

    [Fact]
    public void Reading_line_today() =>
        Assert.Equal("hace 3 min · 16:27", UsageText.Reading(Now.AddMinutes(-3), Now));

    [Fact]
    public void Reading_line_on_another_day() =>
        Assert.Equal("hace 1 d · 2 dic, 16:30", UsageText.Reading(Now.AddDays(-1), Now));

    [Theory]
    [InlineData(-18, " · hace 18 min")]
    [InlineData(0, " · anterior")]
    public void Previous_marker_shows_the_age(int minutes, string expected) =>
        Assert.Equal(
            expected,
            UsageText.PreviousMarker(Reading(ConnectionState.Stale, Now.AddMinutes(minutes)), Now)
        );

    [Fact]
    public void Previous_marker_without_time() =>
        Assert.Equal(
            " · anterior",
            UsageText.PreviousMarker(Reading(ConnectionState.Stale, null), Now)
        );

    [Theory]
    [InlineData(QuotaDisplayState.Current, true, UsageNotice.None, "Conectado")]
    [InlineData(QuotaDisplayState.Previous, true, UsageNotice.None, "Lectura anterior")]
    [InlineData(QuotaDisplayState.Loading, true, UsageNotice.None, "Consultando tu cuota…")]
    [InlineData(QuotaDisplayState.Error, true, UsageNotice.None, "Revisar conexión")]
    [InlineData(QuotaDisplayState.Unavailable, true, UsageNotice.None, "Cuota no disponible")]
    [InlineData(QuotaDisplayState.Disconnected, false, UsageNotice.None, "Desactivado")]
    [InlineData(QuotaDisplayState.Disconnected, true, UsageNotice.None, "Pendiente de lectura")]
    [InlineData(
        QuotaDisplayState.Disconnected,
        true,
        UsageNotice.CodeBridgeMissing,
        "Conecta tu plan"
    )]
    [InlineData(
        QuotaDisplayState.Disconnected,
        true,
        UsageNotice.ReviewNotQueried,
        "Modo de revisión"
    )]
    [InlineData(
        QuotaDisplayState.Error,
        true,
        UsageNotice.DesktopReadingDelayed,
        "Revisar conexión"
    )]
    public void Claude_panel_status(
        QuotaDisplayState state,
        bool enabled,
        UsageNotice notice,
        string expected
    ) => Assert.Equal(expected, UsageText.Status(WidgetIds.Claude, state, enabled, notice));

    [Fact]
    public void A_disconnected_codex_asks_to_connect() =>
        Assert.Equal(
            "Conecta tu plan",
            UsageText.Status(
                WidgetIds.Chatgpt,
                QuotaDisplayState.Disconnected,
                false,
                UsageNotice.None
            )
        );

    [Theory]
    [InlineData(QuotaDisplayState.Loading, true, UsageNotice.None, "Consultando…")]
    [InlineData(QuotaDisplayState.Error, true, UsageNotice.None, "Revisar conexión")]
    [InlineData(
        QuotaDisplayState.Error,
        true,
        UsageNotice.DesktopRateLimited,
        "Consultas limitadas"
    )]
    [InlineData(QuotaDisplayState.Unavailable, true, UsageNotice.None, "Cuota no disponible")]
    [InlineData(QuotaDisplayState.Disconnected, false, UsageNotice.None, "Conectar Claude  ↗")]
    [InlineData(QuotaDisplayState.Disconnected, true, UsageNotice.None, "Pendiente de lectura")]
    [InlineData(
        QuotaDisplayState.Disconnected,
        true,
        UsageNotice.CodeBridgeMissing,
        "Conectar Claude  ↗"
    )]
    [InlineData(
        QuotaDisplayState.Unavailable,
        true,
        UsageNotice.DesktopHistoryMissing,
        "Conectar Claude  ↗"
    )]
    [InlineData(
        QuotaDisplayState.Unavailable,
        true,
        UsageNotice.DesktopHistoryNoReading,
        "Cuota no disponible"
    )]
    [InlineData(
        QuotaDisplayState.Error,
        true,
        UsageNotice.CodeReadingDelayed,
        "Sin lectura todavía"
    )]
    [InlineData(
        QuotaDisplayState.Disconnected,
        true,
        UsageNotice.ReviewNotQueried,
        "Datos de ejemplo"
    )]
    public void Claude_tile_line(
        QuotaDisplayState state,
        bool enabled,
        UsageNotice notice,
        string expected
    ) => Assert.Equal(expected, UsageText.TileLine(WidgetIds.Claude, state, enabled, notice));

    [Theory]
    [InlineData(ClaudeSource.Code, false, "Lectura desde Claude Code")]
    [InlineData(ClaudeSource.Desktop, false, "Lectura desde Claude Desktop")]
    [InlineData(ClaudeSource.Desktop, true, "Lectura desde Claude Desktop · consulta directa")]
    [InlineData(ClaudeSource.Off, false, "")]
    public void Claude_readings_name_their_source_plainly(
        ClaudeSource source,
        bool direct,
        string expected
    ) => Assert.Equal(expected, UsageText.ClaudeSourceLine(source, direct));

    [Theory]
    [InlineData(ClaudeConnectStep.SetUpBridge)]
    [InlineData(ClaudeConnectStep.InstallDesktop)]
    [InlineData(ClaudeConnectStep.ConfirmDesktop)]
    public void Every_connection_step_has_one_sentence(ClaudeConnectStep step)
    {
        string text = UsageText.ClaudeConnectStep(step);

        Assert.NotEmpty(text);
        Assert.EndsWith(".", text);
    }

    [Fact]
    public void A_claude_tile_without_a_source_describes_the_single_connection() =>
        Assert.Equal(
            "Claude: sin conectar. Abre el panel y pulsa Conectar Claude.",
            UsageText.TileDescription(
                WidgetIds.Claude,
                UsageSnapshot.Empty(WidgetIds.Claude, UsageNotice.CodeBridgeMissing),
                true,
                DateTimeOffset.UnixEpoch
            )
        );

    [Fact]
    public void No_step_has_no_sentence() =>
        Assert.Equal("", UsageText.ClaudeConnectStep(ClaudeConnectStep.None));

    [Fact]
    public void A_disconnected_codex_tile_offers_to_connect() =>
        Assert.Equal(
            "Conectar mi plan  ↗",
            UsageText.TileLine(
                WidgetIds.Chatgpt,
                QuotaDisplayState.Disconnected,
                false,
                UsageNotice.None
            )
        );

    [Theory]
    [InlineData(UsageNotice.CodeBridgeMissing, "Configura el puente")]
    [InlineData(UsageNotice.CodeBridgeUnreadable, "Puente ilegible")]
    [InlineData(UsageNotice.DesktopHistoryMissing, "Abre Claude Desktop")]
    [InlineData(UsageNotice.DesktopHistoryTooLarge, "Historial ilegible")]
    [InlineData(UsageNotice.DesktopHistoryUnreadable, "Historial ilegible")]
    [InlineData(UsageNotice.DesktopHistoryUnsupported, "Historial ilegible")]
    [InlineData(UsageNotice.DesktopHistoryTooManySamples, "Historial ilegible")]
    [InlineData(UsageNotice.DesktopHistoryNoPercentages, "Historial ilegible")]
    [InlineData(UsageNotice.DesktopHistoryMultipleAccounts, "Varias cuentas")]
    [InlineData(UsageNotice.DesktopHistoryNoReading, "Sin lectura guardada")]
    [InlineData(UsageNotice.DesktopSessionExpired, "Sesión caducada")]
    [InlineData(UsageNotice.DesktopSessionNeedsRenewal, "Sesión caducada")]
    [InlineData(UsageNotice.DesktopSessionForbidden, "Consulta no permitida")]
    [InlineData(UsageNotice.DesktopRateLimited, "Consultas limitadas")]
    [InlineData(UsageNotice.DesktopRequestFailed, "Sin conexión con Claude")]
    [InlineData(UsageNotice.DesktopConnectionFailed, "Sin conexión con Claude")]
    [InlineData(UsageNotice.DesktopRequestTimedOut, "Claude no respondió")]
    [InlineData(UsageNotice.DesktopSessionWindowsOnly, "Sesión no disponible")]
    [InlineData(UsageNotice.DesktopSessionUnreadable, "Sesión no disponible")]
    [InlineData(UsageNotice.DesktopSessionMissing, "Sesión no disponible")]
    [InlineData(UsageNotice.DesktopSessionAmbiguous, "Varias organizaciones")]
    [InlineData(UsageNotice.CodexExecutableMissing, "Falta codex.exe")]
    [InlineData(UsageNotice.CodexTimedOut, "Codex no respondió")]
    [InlineData(UsageNotice.CodexRequestFailed, "Inicia sesión en Codex")]
    [InlineData(UsageNotice.CodexResponseUnavailable, "Respuesta no disponible")]
    public void Short_failure_reasons(UsageNotice notice, string expected) =>
        Assert.Equal(expected, UsageText.ShortReason(notice));

    [Theory]
    [InlineData(UsageNotice.None)]
    [InlineData(UsageNotice.CodeQuotaAvailable)]
    [InlineData(UsageNotice.CodexLoading)]
    [InlineData(UsageNotice.PreviousReading)]
    public void Notices_that_are_not_failures_have_no_short_reason(UsageNotice notice) =>
        Assert.Null(UsageText.ShortReason(notice));

    [Fact]
    public void Tile_description_of_a_current_reading() =>
        Assert.Equal(
            "Claude: 5 h 67 %, Semana 92 %, casi al límite. 5 h se restablece en 2 h 10 min · hoy 18:40.",
            UsageText.TileDescription(
                WidgetIds.Claude,
                Reading(ConnectionState.Connected, Now, Session, Week),
                true,
                Now
            )
        );

    [Theory]
    [InlineData(84, null)]
    [InlineData(85, "casi al límite")]
    [InlineData(99.4, "casi al límite")]
    [InlineData(100, "al límite")]
    public void Limit_wording(double percent, string? expected) =>
        Assert.Equal(expected, UsageText.Limit(percent));

    [Fact]
    public void Tile_description_of_a_previous_reading() =>
        Assert.Equal(
            "Claude, lectura anterior de hace 18 min: 5 h 67 %. 5 h se restablece en 2 h 10 min · hoy 18:40.",
            UsageText.TileDescription(
                WidgetIds.Claude,
                Reading(ConnectionState.Connected, Now.AddMinutes(-18), Session),
                true,
                Now
            )
        );

    [Fact]
    public void Tile_description_of_a_loading_reading_without_percentages() =>
        Assert.Equal(
            "ChatGPT · Codex: consultando tu cuota…",
            UsageText.TileDescription(
                WidgetIds.Chatgpt,
                Reading(ConnectionState.Loading, null),
                true,
                Now
            )
        );

    [Fact]
    public void Tile_description_never_reads_percentages_of_an_error_without_reading() =>
        Assert.Equal(
            "Claude: revisar conexión",
            UsageText.TileDescription(
                WidgetIds.Claude,
                Reading(ConnectionState.Error, Now),
                true,
                Now
            )
        );

    [Fact]
    public void Tile_description_of_a_disabled_source() =>
        Assert.Equal(
            "Claude: desactivado. Abre el panel y pulsa Conectar Claude.",
            UsageText.TileDescription(
                WidgetIds.Claude,
                UsageSnapshot.Empty(WidgetIds.Claude, ""),
                false,
                Now
            )
        );

    [Theory]
    [InlineData(QuotaDisplayState.Loading, true, "Consultando…")]
    [InlineData(QuotaDisplayState.Error, true, "! Revisar conexión")]
    [InlineData(QuotaDisplayState.Unavailable, true, "Cuota no disponible")]
    [InlineData(QuotaDisplayState.Disconnected, true, "Pendiente de lectura")]
    [InlineData(QuotaDisplayState.Disconnected, false, "Conectar")]
    public void Aggregate_status(QuotaDisplayState state, bool enabled, string expected) =>
        Assert.Equal(expected, UsageText.AggregateStatus(state, enabled, UsageNotice.None));

    [Theory]
    [InlineData(false, "67%")]
    [InlineData(true, "67%*")]
    public void Aggregate_cell_marks_previous_readings(bool previous, string expected) =>
        Assert.Equal(expected, UsageText.AggregateCell(Session, previous));

    [Fact]
    public void Aggregate_cell_without_window_is_a_dash() =>
        Assert.Equal("—", UsageText.AggregateCell(null, false));

    [Fact]
    public void Aggregate_description_of_a_previous_reading() =>
        Assert.Equal(
            "Claude (lectura anterior): 5 h 67 %, Semana 92 %, casi al límite",
            UsageText.AggregateDescription(
                WidgetIds.Claude,
                Reading(ConnectionState.Stale, Now, Session, Week),
                true,
                Now
            )
        );

    [Fact]
    public void Aggregate_description_of_an_error() =>
        Assert.Equal(
            "Codex: revisar conexión",
            UsageText.AggregateDescription(
                WidgetIds.Chatgpt,
                Reading(ConnectionState.Error, null),
                true,
                Now
            )
        );

    [Fact]
    public void Alert_title_names_chatgpt_codex() =>
        Assert.Equal("Cuota de ChatGPT · Codex", UsageText.AlertTitle(WidgetIds.Chatgpt));

    [Fact]
    public void Alert_body_includes_the_reset() =>
        Assert.Equal(
            "Semana: 92 % utilizado. Se restablece en 3 d · dom 6 dic, 16:30.",
            UsageText.AlertBody(Week, Now)
        );

    [Fact]
    public void Panel_message_is_empty_when_current() =>
        Assert.Equal(
            "",
            UsageText.Message(Reading(ConnectionState.Connected, Now, Session), true, Now)
        );

    [Fact]
    public void Panel_message_for_a_connected_source_not_yet_read() =>
        Assert.Equal(
            "Pendiente de la primera lectura. Puedes actualizar en unos segundos.",
            UsageText.Message(UsageSnapshot.Empty(WidgetIds.Chatgpt, ""), true, Now)
        );

    [Fact]
    public void Panel_message_for_a_previous_reading() =>
        Assert.Equal(
            "Última lectura · pendiente de actualizar",
            UsageText.Message(
                Reading(ConnectionState.Connected, Now.AddMinutes(-20), Session),
                true,
                Now
            )
        );
}
