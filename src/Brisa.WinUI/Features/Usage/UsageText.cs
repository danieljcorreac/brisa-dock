using System.Globalization;
using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>
/// Spanish text of the quota tiles, panels, history and alerts. Pure functions of a snapshot and
/// the current time, so one wording serves every view and Core tests can pin it.
/// </summary>
internal static class UsageText
{
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    static readonly string[] Days = ["dom", "lun", "mar", "mié", "jue", "vie", "sáb"];
    static readonly string[] Months =
    [
        "ene",
        "feb",
        "mar",
        "abr",
        "may",
        "jun",
        "jul",
        "ago",
        "sept",
        "oct",
        "nov",
        "dic",
    ];

    public const string PreviousReading = "Lectura anterior";
    public const string NearLimit = "casi al límite";
    public const string AtLimit = "al límite";
    public const string ExpiredWindow = "Esta ventana ya venció. Actualiza para conocer la cuota.";
    public const string ResetUnknown = "Reinicio no facilitado por el proveedor";
    public const string FirstReadingPending =
        "Pendiente de la primera lectura. Puedes actualizar en unos segundos.";
    public const string PreviousMarkerHelp = "* indica una lectura anterior, sin actualizar.";

    /// <summary>Provider name in titles and alerts.</summary>
    public static string ProviderName(string id) =>
        id == WidgetIds.Claude ? "Claude" : "ChatGPT · Codex";

    /// <summary>Provider name in the aggregate tile, where space is short.</summary>
    public static string CompactName(string id) => id == WidgetIds.Claude ? "Claude" : "Codex";

    /// <summary>
    /// Display label of a window: "5 h" for the five-hour session and "Semana" for the weekly
    /// window, whatever label was stored. Stored labels never change.
    /// </summary>
    public static string ShortLabel(QuotaWindow window) =>
        Label(QuotaWindows.DisplayKind(window), window.Label);

    /// <summary>Display label of a stored history label.</summary>
    public static string ShortLabel(string label) => Label(QuotaWindows.KindOf(label), label);

    static string Label(QuotaWindowKind kind, string label) =>
        kind switch
        {
            QuotaWindowKind.Session => QuotaWindows.ShortSession,
            QuotaWindowKind.Week => QuotaWindows.Week,
            QuotaWindowKind.Fable => QuotaWindows.Fable,
            _ => label,
        };

    /// <summary>Visible percentage, as drawn next to a meter: "67%".</summary>
    public static string Percent(double value) => value.ToString("0", Spanish) + "%";

    /// <summary>Spoken percentage: "67 %".</summary>
    static string SpokenPercent(double value) => value.ToString("0", Spanish) + " %";

    /// <summary>"en 2 h 10 min", "en 1 d 4 h", "en 3 d", "en 25 min".</summary>
    public static string Relative(ResetCountdown countdown) =>
        countdown switch
        {
            { Days: >= 2 } => $"en {countdown.Days} d",
            { Days: 1, Hours: 0 } => "en 1 d",
            { Days: 1 } => $"en 1 d {countdown.Hours} h",
            { Hours: > 0, Minutes: 0 } => $"en {countdown.Hours} h",
            { Hours: > 0 } => $"en {countdown.Hours} h {countdown.Minutes} min",
            _ => $"en {countdown.Minutes} min",
        };

    /// <summary>"hoy 18:40", "mañana 07:45", "jue 4 dic, 07:45".</summary>
    public static string Absolute(ResetCountdown countdown)
    {
        var at = countdown.At;
        string time = at.ToString("HH:mm", Spanish);
        return countdown.Day switch
        {
            ResetDay.Today => "hoy " + time,
            ResetDay.Tomorrow => "mañana " + time,
            _ => $"{Days[(int)at.DayOfWeek]} {at.Day} {Months[at.Month - 1]}, {time}",
        };
    }

    /// <summary>"en 2 h 10 min · hoy 18:40".</summary>
    public static string Countdown(ResetCountdown countdown) =>
        Relative(countdown) + " · " + Absolute(countdown);

    /// <summary>The reset line under a quota row.</summary>
    public static string Reset(QuotaWindow window, DateTimeOffset now) =>
        QuotaDisplay.Countdown(window, now) is { } countdown
            ? "Se restablece " + Countdown(countdown)
        : window.ResetsAt.HasValue ? ExpiredWindow
        : ResetUnknown;

    /// <summary>"hace un momento", "hace 18 min", "hace 2 h", "hace 3 d".</summary>
    public static string Age(int minutes) =>
        minutes switch
        {
            < 1 => "hace un momento",
            < 60 => $"hace {minutes} min",
            < 1440 => $"hace {minutes / 60} h",
            _ => $"hace {minutes / 1440} d",
        };

    /// <summary>
    /// The muted run after a tile title for a previous reading: " · hace 18 min", or
    /// " · anterior" when the age is unknown or under a minute.
    /// </summary>
    public static string PreviousMarker(UsageSnapshot snapshot, DateTimeOffset now) =>
        QuotaDisplay.AgeMinutes(snapshot, now) is int minutes and >= 1
            ? " · " + Age(minutes)
            : " · anterior";

    /// <summary>The reading line of a panel: "hace 3 min · 09:14".</summary>
    public static string Reading(DateTimeOffset updated, DateTimeOffset now)
    {
        int minutes = (int)Math.Max(0, Math.Floor((now - updated).TotalMinutes));
        var local = updated.ToOffset(now.Offset);
        string time = local.ToString("HH:mm", Spanish);
        return Age(minutes)
            + " · "
            + (local.Date == now.Date ? time : $"{local.Day} {Months[local.Month - 1]}, {time}");
    }

    /// <summary>State label of a provider panel.</summary>
    public static string Status(
        string id,
        QuotaDisplayState state,
        bool enabled,
        UsageNotice notice
    ) =>
        state switch
        {
            QuotaDisplayState.Current => "Conectado",
            QuotaDisplayState.Previous => PreviousReading,
            QuotaDisplayState.Loading => "Consultando tu cuota…",
            QuotaDisplayState.Error => "Revisar conexión",
            QuotaDisplayState.Unavailable => "Cuota no disponible",
            _ when notice == UsageNotice.ReviewNotQueried => "Modo de revisión",
            _ when !enabled && id == WidgetIds.Claude => "Desactivado",
            _ when enabled && notice == UsageNotice.None => "Pendiente de lectura",
            _ => "Conecta tu plan",
        };

    /// <summary>
    /// Whether the Claude tile's line offers "Conectar Claude": no reading and either no source
    /// in use or a chosen source that has nothing on this computer yet. A source that simply has
    /// not been read yet (startup) is not offered a new connection.
    /// </summary>
    public static bool OffersClaudeConnect(
        QuotaDisplayState state,
        bool enabled,
        UsageNotice notice
    ) =>
        state is QuotaDisplayState.Disconnected or QuotaDisplayState.Unavailable
        && (
            !enabled || notice is UsageNotice.CodeBridgeMissing or UsageNotice.DesktopHistoryMissing
        );

    /// <summary>Where Claude readings come from, in plain words: "Lectura desde Claude Desktop".</summary>
    public static string ClaudeSourceLine(ClaudeSource source, bool direct) =>
        source switch
        {
            ClaudeSource.Code => "Lectura desde Claude Code",
            ClaudeSource.Desktop when direct => "Lectura desde Claude Desktop · consulta directa",
            ClaudeSource.Desktop => "Lectura desde Claude Desktop",
            _ => "",
        };

    /// <summary>The sentence that goes with the step a connection attempt leaves.</summary>
    public static string ClaudeConnectStep(ClaudeConnectStep step) =>
        step switch
        {
            Brisa.Core.ClaudeConnectStep.SetUpBridge =>
                "No hay lecturas de Claude en este equipo. Configura el puente de Claude Code, o abre Claude Desktop e inicia sesión y vuelve a comprobar.",
            Brisa.Core.ClaudeConnectStep.InstallDesktop =>
                "No hay lecturas de Claude en este equipo. Abre Claude Desktop e inicia sesión, y vuelve a comprobar.",
            Brisa.Core.ClaudeConnectStep.ConfirmDesktop =>
                "Claude Desktop tiene una consulta directa que autorizaste antes. Elige si quieres volver a usarla.",
            _ => "",
        };

    /// <summary>
    /// The single line a tile shows when it has no percentages: the state and, for failures, a
    /// short reason.
    /// </summary>
    public static string TileLine(
        string id,
        QuotaDisplayState state,
        bool enabled,
        UsageNotice notice
    ) =>
        state switch
        {
            QuotaDisplayState.Loading => "Consultando…",
            QuotaDisplayState.Error => ShortReason(notice) ?? "Revisar conexión",
            _ when id == WidgetIds.Claude && OffersClaudeConnect(state, enabled, notice) =>
                "Conectar Claude  ↗",
            QuotaDisplayState.Unavailable => "Cuota no disponible",
            QuotaDisplayState.Disconnected when !enabled => "Conectar mi plan  ↗",
            QuotaDisplayState.Disconnected => ShortReason(notice) ?? "Pendiente de lectura",
            _ => "",
        };

    /// <summary>A short reason for a failure notice, sized for a tile line.</summary>
    public static string? ShortReason(UsageNotice notice) =>
        notice switch
        {
            UsageNotice.CodeBridgeMissing => "Configura el puente",
            UsageNotice.CodeBridgeUnreadable => "Puente ilegible",
            UsageNotice.DesktopHistoryMissing => "Abre Claude Desktop",
            UsageNotice.DesktopHistoryTooLarge
            or UsageNotice.DesktopHistoryUnreadable
            or UsageNotice.DesktopHistoryUnsupported
            or UsageNotice.DesktopHistoryTooManySamples
            or UsageNotice.DesktopHistoryNoPercentages => "Historial ilegible",
            UsageNotice.DesktopHistoryMultipleAccounts => "Varias cuentas",
            UsageNotice.DesktopHistoryNoReading => "Sin lectura guardada",
            UsageNotice.DesktopSessionExpired or UsageNotice.DesktopSessionNeedsRenewal =>
                "Sesión caducada",
            UsageNotice.DesktopSessionForbidden => "Consulta no permitida",
            UsageNotice.DesktopRateLimited => "Consultas limitadas",
            UsageNotice.DesktopRequestFailed or UsageNotice.DesktopConnectionFailed =>
                "Sin conexión con Claude",
            UsageNotice.DesktopRequestTimedOut => "Claude no respondió",
            UsageNotice.DesktopSessionWindowsOnly
            or UsageNotice.DesktopSessionUnreadable
            or UsageNotice.DesktopSessionMissing => "Sesión no disponible",
            UsageNotice.DesktopSessionAmbiguous => "Varias organizaciones",
            UsageNotice.CodexExecutableMissing => "Falta codex.exe",
            UsageNotice.CodexTimedOut => "Codex no respondió",
            UsageNotice.CodexRequestFailed => "Inicia sesión en Codex",
            UsageNotice.CodexResponseUnavailable => "Respuesta no disponible",
            UsageNotice.CodeReadingDelayed or UsageNotice.DesktopReadingDelayed =>
                "Sin lectura todavía",
            UsageNotice.ReviewNotQueried => "Datos de ejemplo",
            _ => null,
        };

    /// <summary>
    /// Message under a panel's state label: the provider notice, or what happens next for a
    /// connected source that has not been read yet. Empty when connected.
    /// </summary>
    public static string Message(UsageSnapshot snapshot, bool enabled, DateTimeOffset now)
    {
        var state = QuotaDisplay.StateOf(snapshot, now);
        if (state == QuotaDisplayState.Current)
            return "";
        string notice = UsageNoticeText.Describe(snapshot.WithFreshness(now));
        return !string.IsNullOrWhiteSpace(notice) ? notice
            : state == QuotaDisplayState.Previous ? "Última lectura · pendiente de actualizar"
            : state == QuotaDisplayState.Disconnected && enabled ? FirstReadingPending
            : "";
    }

    /// <summary>"casi al límite" from 85 %, "al límite" at 100 %, otherwise null.</summary>
    public static string? Limit(double percent) =>
        percent >= 100 ? AtLimit
        : QuotaDisplay.NearLimit(percent) ? NearLimit
        : null;

    static string Windows(IEnumerable<QuotaWindow> windows) =>
        string.Join(
            ", ",
            windows.Select(w =>
                ShortLabel(w)
                + " "
                + SpokenPercent(w.UsedPercent)
                + (Limit(w.UsedPercent) is { } limit ? ", " + limit : "")
            )
        );

    /// <summary>
    /// The live description of a provider tile (help text and tooltip): name, every percentage,
    /// the next reset and whether the reading is a previous one.
    /// </summary>
    public static string TileDescription(
        string id,
        UsageSnapshot snapshot,
        bool enabled,
        DateTimeOffset now
    )
    {
        var state = QuotaDisplay.StateOf(snapshot, now);
        string name = ProviderName(id);
        if (id == WidgetIds.Claude && OffersClaudeConnect(state, enabled, snapshot.Notice))
            return name
                + (enabled ? ": sin conectar" : ": desactivado")
                + ". Abre el panel y pulsa Conectar Claude.";
        if (state is not (QuotaDisplayState.Current or QuotaDisplayState.Previous))
            return name
                + ": "
                + Status(id, state, enabled, snapshot.Notice).ToLower(Spanish)
                + (ShortReason(snapshot.Notice) is { } reason ? ". " + reason : "");
        string text = name;
        if (state == QuotaDisplayState.Previous)
            text +=
                ", "
                + PreviousReading.ToLower(Spanish)
                + (
                    QuotaDisplay.AgeMinutes(snapshot, now) is int age and >= 1
                        ? " de " + Age(age)
                        : ""
                );
        text += ": " + Windows(snapshot.Windows) + ".";
        if (QuotaDisplay.NextReset(snapshot.Windows, now) is var (window, countdown))
            text += $" {ShortLabel(window)} se restablece {Countdown(countdown)}.";
        return text;
    }

    /// <summary>What an aggregate tile row shows when it has no percentages.</summary>
    public static string AggregateStatus(
        QuotaDisplayState state,
        bool enabled,
        UsageNotice notice
    ) =>
        state switch
        {
            QuotaDisplayState.Loading => "Consultando…",
            QuotaDisplayState.Error => "! " + (ShortReason(notice) ?? "Revisar conexión"),
            QuotaDisplayState.Unavailable => "Cuota no disponible",
            _ when enabled => ShortReason(notice) ?? "Pendiente de lectura",
            _ => "Conectar",
        };

    /// <summary>Joins spoken parts into sentences without doubling a final stop or ellipsis.</summary>
    public static string Sentences(IEnumerable<string> parts) =>
        string.Join(" ", parts.Select(p => p.EndsWith('.') || p.EndsWith('…') ? p : p + "."));

    /// <summary>One aggregate cell: a percentage (with * for a previous reading) or "—".</summary>
    public static string AggregateCell(QuotaWindow? window, bool previous) =>
        window == null ? "—" : Percent(window.UsedPercent) + (previous ? "*" : "");

    /// <summary>Spoken part of one provider in the aggregate tile.</summary>
    public static string AggregateDescription(
        string id,
        UsageSnapshot snapshot,
        bool enabled,
        DateTimeOffset now
    )
    {
        var state = QuotaDisplay.StateOf(snapshot, now);
        string name = CompactName(id);
        if (state is not (QuotaDisplayState.Current or QuotaDisplayState.Previous))
            return name
                + ": "
                + AggregateStatus(state, enabled, snapshot.Notice)
                    .TrimStart('!', ' ')
                    .ToLower(Spanish);
        var shown = QuotaDisplay.AggregateColumns(snapshot.Windows).OfType<QuotaWindow>();
        return name
            + (
                state == QuotaDisplayState.Previous
                    ? " (" + PreviousReading.ToLower(Spanish) + ")"
                    : ""
            )
            + ": "
            + Windows(shown);
    }

    /// <summary>Title of a quota alert notification.</summary>
    public static string AlertTitle(string id) => "Cuota de " + ProviderName(id);

    /// <summary>Body of a quota alert: "Semana: 92 % utilizado. Se restablece en 2 d · …".</summary>
    public static string AlertBody(QuotaWindow window, DateTimeOffset now) =>
        $"{ShortLabel(window)}: {SpokenPercent(window.UsedPercent)} utilizado."
        + (
            QuotaDisplay.Countdown(window, now) is { } countdown
                ? " Se restablece " + Countdown(countdown) + "."
                : ""
        );
}
