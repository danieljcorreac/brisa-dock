using System.IO;
using Brisa.Core;
using Windows.Storage;
using Windows.Storage.Pickers;

namespace Brisa.WinUI;

internal sealed partial class CalendarFeature
{
    async Task ImportCalendar()
    {
        var picker = new FileOpenPicker();
        picker.FileTypeFilter.Add(".ics");
        try
        {
            var file = await windowServices.PickForPanel(picker, () =>
                picker.PickSingleFileAsync()
            );
            if (file == null || work.Closing)
                return;
            if ((await file.GetBasicPropertiesAsync()).Size > ICalendar.MaxBytes)
                throw new InvalidDataException();
            var import = ICalendar.Parse(await FileIO.ReadTextAsync(file));
            if (work.Closing)
                return;
            var body = Ui.Stack(12);
            body.Children.Add(Ui.Text(file.Name, 18, bold: true));
            var replaced = ICalendar.Replaced(settings.Events, import.Events);
            int updates = replaced.Count;
            body.Children.Add(
                Ui.Text(
                    $"{import.Events.Count - updates} eventos nuevos · {updates} actualizaciones\n{import.Omitted} eventos omitidos",
                    14
                )
            );
            if (replaced.Count > 0)
            {
                // Name what will be overwritten before anything changes.
                var list = Ui.Stack(4);
                list.Children.Add(
                    Ui.Text(
                        replaced.Count == 1
                            ? "Se reemplazará este evento con la versión del archivo:"
                            : $"Se reemplazarán estos {replaced.Count} eventos con la versión del archivo:",
                        12,
                        Ui.TextColor,
                        true
                    )
                );
                foreach (var item in replaced.Take(8))
                    list.Children.Add(
                        Ui.Text(
                            $"{item.Title} · {item.Start.LocalDateTime.ToString("d MMM yyyy", Ui.Spanish)}",
                            12
                        )
                    );
                if (replaced.Count > 8)
                    list.Children.Add(Ui.Text($"y {replaced.Count - 8} más", 12, Ui.MutedColor));
                list.Children.Add(
                    Ui.Text(
                        "Podrás deshacer la importación mientras el calendario siga abierto.",
                        11,
                        Ui.MutedColor
                    )
                );
                body.Children.Add(Ui.Card(list, 12));
            }
            body.Children.Add(
                Ui.Text(
                    "Se admiten eventos individuales, días completos y series diarias, semanales, mensuales o anuales, con excepciones. Se omiten las reglas no compatibles. Los archivos no activan recordatorios nuevos. Importar otra vez el mismo UID actualiza la serie sin duplicarla.",
                    12,
                    Ui.MutedColor
                )
            );
            foreach (var item in import.Events.Take(5))
                body.Children.Add(
                    Ui.Text($"{item.Start.LocalDateTime:dd/MM/yyyy HH:mm} · {item.Title}", 12)
                );
            var apply = Ui.Button(
                "Importar estos eventos",
                "Confirmar importación de calendario",
                () =>
                {
                    try
                    {
                        var change = ICalendar.Apply(settings.Events, import.Events);
                        preferences.Save();
                        lastCalendarReminderCheck = DateTimeOffset.MinValue;
                        OfferUndo(
                            $"Importados: {Ui.Count(change.Added.Count, "evento nuevo", "eventos nuevos")} y {Ui.Count(change.Replaced.Count, "actualizado", "actualizados")}.",
                            "Deshacer importación",
                            () =>
                            {
                                ICalendar.Undo(settings.Events, change);
                                lastCalendarReminderCheck = DateTimeOffset.MinValue;
                                preferences.Save();
                            }
                        );
                        ShowCalendar();
                    }
                    catch (InvalidDataException e)
                    {
                        panels.ShowMessage("No se pudo importar", FailureText.Describe(e));
                    }
                },
                true
            );
            apply.IsEnabled = import.Events.Count > 0;
            body.Children.Add(apply);
            body.Children.Add(Ui.Button("Cancelar", "Cancelar importación", ShowCalendar));
            panels.ShowPage(
                PageIds.CalendarImport,
                "Revisar calendario",
                "IMPORTACIÓN LOCAL",
                body
            );
        }
        catch (Exception e)
            when (e
                    is IOException
                        or InvalidDataException
                        or UnauthorizedAccessException
                        or System.Runtime.InteropServices.COMException
            )
        {
            panels.ShowMessage(
                "Calendario no válido",
                "Elige un archivo .ics completo de hasta 5 MB. No se modificaron tus eventos."
            );
        }
    }

    async Task ExportCalendar()
    {
        var picker = new FileSavePicker
        {
            SuggestedFileName =
                "Brisa-calendario-" + time.GetLocalNow().DateTime.ToString("yyyyMMdd"),
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
        };
        picker.FileTypeChoices.Add("Calendario iCalendar", new List<string> { ".ics" });
        try
        {
            var file = await windowServices.PickForPanel(picker, () => picker.PickSaveFileAsync());
            if (file == null || work.Closing)
                return;
            await FileIO.WriteTextAsync(file, ICalendar.Export(settings.Events));
            panels.ShowMessage(
                "Calendario exportado",
                "Se guardaron los eventos activos en "
                    + file.Name
                    + ". Los archivados y las preferencias de aviso no se exportan."
            );
        }
        catch (Exception e)
            when (e
                    is IOException
                        or UnauthorizedAccessException
                        or System.Runtime.InteropServices.COMException
            )
        {
            panels.ShowMessage(
                "No se pudo exportar",
                "Elige una carpeta que permita guardar archivos."
            );
        }
    }
}
