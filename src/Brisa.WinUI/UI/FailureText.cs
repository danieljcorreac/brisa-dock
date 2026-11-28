using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>Spanish user-facing text for coded Core failures.</summary>
internal static class FailureText
{
    /// <summary>The text to show for an exception: coded failures resolve here, others keep their message.</summary>
    public static string Describe(Exception error)
    {
        if (Failure.CodeOf(error) is not { } code)
            return error.Message;
        string text = Describe(code);
        // Keep the parameter suffix the framework appended to the original argument messages.
        return error is ArgumentException { ParamName: { } parameter }
            ? new ArgumentException(text, parameter).Message
            : text;
    }

    public static string Describe(FailureCode code) =>
        code switch
        {
            FailureCode.BackupTooLarge => "La copia supera el límite de 5 MB.",
            FailureCode.BackupEmpty => "La copia está vacía.",
            FailureCode.BackupIncompatible => "No es una copia compatible de Brisa.",
            FailureCode.BackupDuplicateFields =>
                "La copia contiene campos repetidos y no se puede interpretar con seguridad.",
            FailureCode.UpdateMetadataInvalid =>
                "La publicación de GitHub no tiene un formato válido.",
            FailureCode.UpdateVersionInvalid => "La versión publicada no es válida.",
            FailureCode.UpdateAssetMissing =>
                "La versión no tiene un paquete único para Windows x64.",
            FailureCode.UpdateAssetUnverifiable =>
                "El paquete no tiene un tamaño o una huella verificable.",
            FailureCode.DownloadIncomplete => "La descarga está incompleta.",
            FailureCode.DownloadDigestMismatch =>
                "La huella de la descarga no coincide con GitHub.",
            FailureCode.UpdateVersionMismatch =>
                "La versión del paquete no coincide con la publicación.",
            FailureCode.UpdateNotPublished =>
                "No hay una versión pública disponible. Puedes volver a intentarlo más tarde.",
            FailureCode.UpdateRateLimited =>
                "GitHub ha limitado temporalmente las consultas. Espera un poco antes de volver a intentarlo.",
            FailureCode.DownloadTooLarge => "La descarga supera su tamaño permitido.",
            FailureCode.PackagePathEmpty => "El paquete contiene una ruta vacía.",
            FailureCode.PackagePathInvalid => "El paquete contiene una ruta no válida.",
            FailureCode.PackageForbiddenFiles =>
                "El paquete contiene datos o archivos no distribuibles.",
            FailureCode.ManifestDuplicateFields => "El manifiesto contiene campos repetidos.",
            FailureCode.PackageFileTooLarge => "Un archivo supera el tamaño declarado.",
            FailureCode.PackageIncomplete => "El paquete está incompleto.",
            FailureCode.PackageFileCount => "El paquete contiene demasiados archivos o está vacío.",
            FailureCode.PackageLinks => "El paquete contiene enlaces.",
            FailureCode.PackageLimits => "El paquete supera sus límites o repite rutas.",
            FailureCode.ManifestMissing => "No se encontró un manifiesto válido.",
            FailureCode.ManifestTooLarge => "El manifiesto supera su tamaño declarado.",
            FailureCode.ManifestIncomplete => "El manifiesto está incompleto.",
            FailureCode.ManifestUnrecognized => "No se reconoce el manifiesto.",
            FailureCode.PackageIncompatible => "El paquete no es compatible.",
            FailureCode.PackageFilesMismatch => "Los archivos no coinciden con el manifiesto.",
            FailureCode.ExtractionNeedsSeekableStream =>
                "La extracción requiere un flujo reposicionable.",
            FailureCode.ExtractionFolderNotNew => "La carpeta de extracción debe ser nueva.",
            FailureCode.ExtractionLink => "La ruta de extracción contiene un enlace.",
            FailureCode.ExtractionOutsideTemporaryFolder => "Ruta fuera de la carpeta temporal.",
            FailureCode.CalendarRecurrenceUnsupported => "La regla de repetición no es compatible.",
            FailureCode.CalendarTimeZoneUnrecognized => "Zona horaria no reconocida.",
            FailureCode.CalendarEventInvalid =>
                "La cita debe conservar el tipo y tener título y duración válidos.",
            FailureCode.CalendarSeriesChangeLimit =>
                "La serie ha alcanzado el límite de cambios individuales.",
            FailureCode.CalendarTimeZoneUnsupported => "Zona horaria no compatible.",
            FailureCode.CalendarTimeNonexistent => "Hora inexistente.",
            FailureCode.CalendarTooLarge => "El calendario supera 5 MB.",
            FailureCode.CalendarIncomplete => "No es un archivo iCalendar completo.",
            FailureCode.CalendarEndMissing => "El evento necesita fecha final.",
            FailureCode.CalendarEventLimit => "El calendario superaría el límite de 1000 eventos.",
            FailureCode.TaskTextLength => "Escribe una tarea de entre 1 y 300 caracteres.",
            FailureCode.TaskReminderNotFuture => "El nuevo recordatorio debe ser futuro.",
            FailureCode.StartupExecutableInvalid => "El ejecutable de inicio no es valido.",
            FailureCode.StartupPathTooLong =>
                "La ruta supera el limite admitido para el inicio de Windows.",
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };
}
