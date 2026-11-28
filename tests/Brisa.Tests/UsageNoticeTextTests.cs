using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class UsageNoticeTextTests
{
    [Theory]
    [InlineData(
        UsageNotice.CodeBridgeMissing,
        "Todavía no hay lecturas de Claude Code en este equipo."
    )]
    [InlineData(UsageNotice.CodeBridgeUnreadable, "No se pudo leer la última lectura de Claude.")]
    [InlineData(UsageNotice.CodeQuotaAvailable, "Cuota del plan de Claude")]
    [InlineData(UsageNotice.CodeQuotaUnavailable, "Claude Code aún no ha facilitado límites.")]
    [InlineData(
        UsageNotice.DesktopDirectQuotaAvailable,
        "Cuotas de tu cuenta de Claude · consulta directa"
    )]
    [InlineData(
        UsageNotice.DesktopDirectQuotaUnavailable,
        "Claude no ha facilitado porcentajes de cuota."
    )]
    [InlineData(UsageNotice.CodexExecutableMissing, "Selecciona codex.exe o instala Codex CLI.")]
    [InlineData(UsageNotice.CodexTimedOut, "Codex no respondió a tiempo. Vuelve a intentarlo.")]
    [InlineData(
        UsageNotice.CodexRequestFailed,
        "No se pudo consultar la cuota. Comprueba que Codex CLI tenga sesión iniciada."
    )]
    [InlineData(UsageNotice.CodexResponseUnavailable, "Respuesta de cuota no disponible.")]
    [InlineData(
        UsageNotice.CodexPlanWithoutLimits,
        "El servicio no ha devuelto límites para este plan."
    )]
    [InlineData(UsageNotice.CodexQuotaAvailable, "Límites del plan · Codex")]
    [InlineData(UsageNotice.CodexQuotaWithoutWindows, "Sin ventanas de cuota disponibles")]
    [InlineData(UsageNotice.CodexLoading, "Consultando mediante Codex CLI…")]
    [InlineData(
        UsageNotice.ReviewNotQueried,
        "Datos de ejemplo: en este modo no se consulta a Claude."
    )]
    [InlineData(
        UsageNotice.CodeReadingDelayed,
        "Todavía no ha llegado ninguna lectura de Claude Code. Usa Claude Code con el puente configurado o pulsa Conectar Claude para buscar otra fuente."
    )]
    [InlineData(
        UsageNotice.DesktopReadingDelayed,
        "Todavía no ha llegado ninguna lectura de Claude Desktop. Abre Claude Desktop e inicia sesión, o pulsa Conectar Claude para buscar otra fuente."
    )]
    public void Parser_and_provider_statuses_keep_the_original_Spanish_text(
        UsageNotice notice,
        string expected
    ) =>
        Assert.Equal(
            expected,
            UsageNoticeText.Describe(UsageSnapshot.Empty(WidgetIds.Claude, notice))
        );

    [Theory]
    [InlineData(
        UsageNotice.DesktopSessionExpired,
        "La sesión de Desktop ha caducado. Abre Claude para renovarla."
    )]
    [InlineData(
        UsageNotice.DesktopSessionForbidden,
        "Claude no permite consultar las cuotas con esta sesión de Desktop."
    )]
    [InlineData(
        UsageNotice.DesktopRateLimited,
        "Claude ha limitado las consultas. Se reintentará más tarde."
    )]
    [InlineData(
        UsageNotice.DesktopRequestFailed,
        "No se pudo consultar la cuota de Claude. Se reintentará más tarde."
    )]
    [InlineData(
        UsageNotice.DesktopRequestTimedOut,
        "Claude no respondió a tiempo. Se reintentará más tarde."
    )]
    [InlineData(
        UsageNotice.DesktopConnectionFailed,
        "No se pudo consultar la cuota de Claude. Comprueba la conexión y vuelve a intentarlo."
    )]
    [InlineData(
        UsageNotice.DesktopSessionWindowsOnly,
        "La consulta de la sesión Desktop sólo está disponible en Windows."
    )]
    [InlineData(
        UsageNotice.DesktopSessionUnreadable,
        "No se pudo acceder a la sesión cifrada de Desktop. Abre Claude e inténtalo de nuevo."
    )]
    [InlineData(
        UsageNotice.DesktopSessionMissing,
        "No se encontró una sesión compatible de Claude Desktop."
    )]
    [InlineData(
        UsageNotice.DesktopSessionNeedsRenewal,
        "Abre Claude Desktop para renovar su sesión de cuenta y vuelve a actualizar."
    )]
    [InlineData(
        UsageNotice.DesktopSessionAmbiguous,
        "Desktop tiene sesiones de varias organizaciones. No se consultará una cuenta ambigua."
    )]
    public void Direct_desktop_failures_keep_the_original_Spanish_text(
        UsageNotice notice,
        string expected
    ) =>
        Assert.Equal(
            expected,
            UsageNoticeText.Describe(
                UsageSnapshot.Empty(WidgetIds.Claude, "") with
                {
                    Notice = notice,
                }
            )
        );

    [Fact]
    public void Retained_readings_keep_the_original_failure_suffix()
    {
        var snapshot = UsageSnapshot.Empty(WidgetIds.Claude, "") with
        {
            Notice = UsageNotice.DesktopRateLimited,
            RetainedAfterFailure = true,
        };
        Assert.Equal(
            "Claude ha limitado las consultas. Se reintentará más tarde. Se conserva la última lectura, sin actualizar.",
            UsageNoticeText.Describe(snapshot)
        );
    }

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
