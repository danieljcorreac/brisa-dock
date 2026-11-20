using Brisa.Core;

namespace Brisa.WinUI;

internal static class UsageNoticeText
{
    public static string Describe(UsageSnapshot snapshot) =>
        DescribeNotice(snapshot)
        + (snapshot.RetainedAfterFailure ? " Se conserva la última lectura, sin actualizar." : "");

    static string DescribeNotice(UsageSnapshot snapshot) =>
        snapshot.Notice switch
        {
            UsageNotice.None => snapshot.Message,
            UsageNotice.DesktopHistoryMissing =>
                "Abre Claude Desktop e inicia sesión. Todavía no se encuentra su historial local de cuotas.",
            UsageNotice.DesktopHistoryTooLarge =>
                "El historial de Claude Desktop supera el tamaño admitido.",
            UsageNotice.DesktopHistoryUnreadable =>
                "No se pudo leer el historial de Claude Desktop. Puede estar actualizándose; vuelve a comprobarlo.",
            UsageNotice.DesktopHistoryUnsupported =>
                "El formato del historial de Claude Desktop no es compatible con esta versión de Brisa.",
            UsageNotice.DesktopHistoryTooManySamples =>
                "El historial de Claude Desktop tiene demasiadas muestras.",
            UsageNotice.DesktopHistoryMultipleAccounts =>
                "El historial contiene varias cuentas u organizaciones. Usa Claude Code para evitar mezclar sus cuotas.",
            UsageNotice.DesktopHistoryNoReading =>
                "Claude Desktop todavía no ha guardado una lectura de cuotas válida.",
            UsageNotice.DesktopHistoryAvailable =>
                "Cuota guardada por Claude Desktop. Las fechas de reinicio no están disponibles en este historial.",
            UsageNotice.DesktopHistoryNoPercentages =>
                "La última lectura de Claude Desktop no contiene porcentajes válidos.",
            UsageNotice.PreviousReading => "Última lectura · pendiente de actualizar",
            UsageNotice.DesktopSessionExpired =>
                "La sesión de Desktop ha caducado. Abre Claude para renovarla.",
            UsageNotice.DesktopSessionForbidden =>
                "Claude no permite consultar las cuotas con esta sesión de Desktop.",
            UsageNotice.DesktopRateLimited =>
                "Claude ha limitado las consultas. Se reintentará más tarde.",
            UsageNotice.DesktopRequestFailed =>
                "No se pudo consultar la cuota de Claude. Se reintentará más tarde.",
            UsageNotice.DesktopRequestTimedOut =>
                "Claude no respondió a tiempo. Se reintentará más tarde.",
            UsageNotice.DesktopConnectionFailed =>
                "No se pudo consultar la cuota de Claude. Comprueba la conexión y vuelve a intentarlo.",
            UsageNotice.DesktopSessionWindowsOnly =>
                "La consulta de la sesión Desktop sólo está disponible en Windows.",
            UsageNotice.DesktopSessionUnreadable =>
                "No se pudo acceder a la sesión cifrada de Desktop. Abre Claude e inténtalo de nuevo.",
            UsageNotice.DesktopSessionMissing =>
                "No se encontró una sesión compatible de Claude Desktop.",
            UsageNotice.DesktopSessionNeedsRenewal =>
                "Abre Claude Desktop para renovar su sesión de cuenta y vuelve a actualizar.",
            UsageNotice.DesktopSessionAmbiguous =>
                "Desktop tiene sesiones de varias organizaciones. No se consultará una cuenta ambigua.",
            _ => throw new ArgumentOutOfRangeException(
                nameof(snapshot),
                snapshot.Notice,
                "Unknown quota notice."
            ),
        };
}
