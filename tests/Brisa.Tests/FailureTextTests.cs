using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class FailureTextTests
{
    [Theory]
    [InlineData(FailureCode.BackupTooLarge, "La copia supera el límite de 5 MB.")]
    [InlineData(FailureCode.BackupEmpty, "La copia está vacía.")]
    [InlineData(FailureCode.BackupIncompatible, "No es una copia compatible de Brisa.")]
    [InlineData(
        FailureCode.BackupDuplicateFields,
        "La copia contiene campos repetidos y no se puede interpretar con seguridad."
    )]
    [InlineData(
        FailureCode.UpdateMetadataInvalid,
        "La publicación de GitHub no tiene un formato válido."
    )]
    [InlineData(FailureCode.UpdateVersionInvalid, "La versión publicada no es válida.")]
    [InlineData(
        FailureCode.UpdateAssetMissing,
        "La versión no tiene un paquete único para Windows x64."
    )]
    [InlineData(
        FailureCode.UpdateAssetUnverifiable,
        "El paquete no tiene un tamaño o una huella verificable."
    )]
    [InlineData(FailureCode.DownloadIncomplete, "La descarga está incompleta.")]
    [InlineData(
        FailureCode.DownloadDigestMismatch,
        "La huella de la descarga no coincide con GitHub."
    )]
    [InlineData(
        FailureCode.UpdateVersionMismatch,
        "La versión del paquete no coincide con la publicación."
    )]
    [InlineData(
        FailureCode.UpdateNotPublished,
        "No hay una versión pública disponible. Puedes volver a intentarlo más tarde."
    )]
    [InlineData(
        FailureCode.UpdateRateLimited,
        "GitHub ha limitado temporalmente las consultas. Espera un poco antes de volver a intentarlo."
    )]
    [InlineData(FailureCode.DownloadTooLarge, "La descarga supera su tamaño permitido.")]
    [InlineData(FailureCode.PackagePathEmpty, "El paquete contiene una ruta vacía.")]
    [InlineData(FailureCode.PackagePathInvalid, "El paquete contiene una ruta no válida.")]
    [InlineData(
        FailureCode.PackageForbiddenFiles,
        "El paquete contiene datos o archivos no distribuibles."
    )]
    [InlineData(FailureCode.ManifestDuplicateFields, "El manifiesto contiene campos repetidos.")]
    [InlineData(FailureCode.PackageFileTooLarge, "Un archivo supera el tamaño declarado.")]
    [InlineData(FailureCode.PackageIncomplete, "El paquete está incompleto.")]
    [InlineData(
        FailureCode.PackageFileCount,
        "El paquete contiene demasiados archivos o está vacío."
    )]
    [InlineData(FailureCode.PackageLinks, "El paquete contiene enlaces.")]
    [InlineData(FailureCode.PackageLimits, "El paquete supera sus límites o repite rutas.")]
    [InlineData(FailureCode.ManifestMissing, "No se encontró un manifiesto válido.")]
    [InlineData(FailureCode.ManifestTooLarge, "El manifiesto supera su tamaño declarado.")]
    [InlineData(FailureCode.ManifestIncomplete, "El manifiesto está incompleto.")]
    [InlineData(FailureCode.ManifestUnrecognized, "No se reconoce el manifiesto.")]
    [InlineData(FailureCode.PackageIncompatible, "El paquete no es compatible.")]
    [InlineData(FailureCode.PackageFilesMismatch, "Los archivos no coinciden con el manifiesto.")]
    [InlineData(
        FailureCode.ExtractionNeedsSeekableStream,
        "La extracción requiere un flujo reposicionable."
    )]
    [InlineData(FailureCode.ExtractionFolderNotNew, "La carpeta de extracción debe ser nueva.")]
    [InlineData(FailureCode.ExtractionLink, "La ruta de extracción contiene un enlace.")]
    [InlineData(FailureCode.ExtractionOutsideTemporaryFolder, "Ruta fuera de la carpeta temporal.")]
    [InlineData(
        FailureCode.CalendarRecurrenceUnsupported,
        "La regla de repetición no es compatible."
    )]
    [InlineData(FailureCode.CalendarTimeZoneUnrecognized, "Zona horaria no reconocida.")]
    [InlineData(
        FailureCode.CalendarEventInvalid,
        "La cita debe conservar el tipo y tener título y duración válidos."
    )]
    [InlineData(
        FailureCode.CalendarSeriesChangeLimit,
        "La serie ha alcanzado el límite de cambios individuales."
    )]
    [InlineData(FailureCode.CalendarTimeZoneUnsupported, "Zona horaria no compatible.")]
    [InlineData(FailureCode.CalendarTimeNonexistent, "Hora inexistente.")]
    [InlineData(FailureCode.CalendarTooLarge, "El calendario supera 5 MB.")]
    [InlineData(FailureCode.CalendarIncomplete, "No es un archivo iCalendar completo.")]
    [InlineData(FailureCode.CalendarEndMissing, "El evento necesita fecha final.")]
    [InlineData(
        FailureCode.CalendarEventLimit,
        "El calendario superaría el límite de 1000 eventos."
    )]
    [InlineData(FailureCode.TaskTextLength, "Escribe una tarea de entre 1 y 300 caracteres.")]
    [InlineData(FailureCode.TaskReminderNotFuture, "El nuevo recordatorio debe ser futuro.")]
    [InlineData(FailureCode.StartupExecutableInvalid, "El ejecutable de inicio no es valido.")]
    [InlineData(
        FailureCode.StartupPathTooLong,
        "La ruta supera el limite admitido para el inicio de Windows."
    )]
    public void Coded_failures_keep_their_original_Spanish_text(
        FailureCode code,
        string expected
    ) => Assert.Equal(expected, FailureText.Describe(code));

    [Fact]
    public void Every_failure_code_has_text() =>
        Assert.All(Enum.GetValues<FailureCode>(), code =>
            Assert.False(string.IsNullOrWhiteSpace(FailureText.Describe(code)))
        );

    [Fact]
    public void Task_edit_failures_show_the_original_messages()
    {
        var item = new TodoItem("1", "x");
        var now = DateTimeOffset.UtcNow;
        var empty = Assert.Throws<ArgumentException>(() =>
            TaskEditing.Change(item, " ", null, now)
        );
        var past = Assert.Throws<ArgumentException>(() =>
            TaskEditing.Change(item, "x", now.AddDays(-1), now)
        );
        Assert.Equal("Escribe una tarea de entre 1 y 300 caracteres.", FailureText.Describe(empty));
        Assert.Equal("El nuevo recordatorio debe ser futuro.", FailureText.Describe(past));
    }

    [Fact]
    public void Startup_command_failures_keep_the_framework_parameter_suffix()
    {
        var error = Assert.Throws<ArgumentException>(() => StartupCommand.Build("notepad"));
        Assert.Equal(
            new ArgumentException("El ejecutable de inicio no es valido.", "executable").Message,
            FailureText.Describe(error)
        );
    }

    [Fact]
    public void Uncoded_exceptions_keep_their_own_message() =>
        Assert.Equal("boom", FailureText.Describe(new InvalidOperationException("boom")));
}
