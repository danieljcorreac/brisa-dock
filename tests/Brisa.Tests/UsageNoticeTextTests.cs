using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageNoticeTextTests
{
    [Theory]
    [InlineData(
        UsageNotice.DesktopHistoryMissing,
        "Abre Claude Desktop e inicia sesión. Todavía no se encuentra su historial local de cuotas."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryTooLarge,
        "El historial de Claude Desktop supera el tamaño admitido."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryUnreadable,
        "No se pudo leer el historial de Claude Desktop. Puede estar actualizándose; vuelve a comprobarlo."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryUnsupported,
        "El formato del historial de Claude Desktop no es compatible con esta versión de Brisa."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryTooManySamples,
        "El historial de Claude Desktop tiene demasiadas muestras."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryMultipleAccounts,
        "El historial contiene varias cuentas u organizaciones. Usa Claude Code para evitar mezclar sus cuotas."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryNoReading,
        "Claude Desktop todavía no ha guardado una lectura de cuotas válida."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryAvailable,
        "Cuota guardada por Claude Desktop. Las fechas de reinicio no están disponibles en este historial."
    )]
    [InlineData(
        UsageNotice.DesktopHistoryNoPercentages,
        "La última lectura de Claude Desktop no contiene porcentajes válidos."
    )]
    [InlineData(UsageNotice.PreviousReading, "Última lectura · pendiente de actualizar")]
    public void Migrated_quota_notices_keep_the_original_Spanish_text(
        UsageNotice notice,
        string expected
    )
    {
        var snapshot = UsageSnapshot.Empty(WidgetIds.Claude, "") with { Notice = notice };
        Assert.Equal(expected, UsageNoticeText.Describe(snapshot));
    }
}
