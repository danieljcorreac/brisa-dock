using Brisa.Core;

namespace Brisa.WinUI;

internal static class UsageNoticeText
{
    public static string Describe(UsageSnapshot snapshot) =>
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
            _ => throw new ArgumentOutOfRangeException(
                nameof(snapshot),
                snapshot.Notice,
                "Unknown quota notice."
            ),
        };
}
