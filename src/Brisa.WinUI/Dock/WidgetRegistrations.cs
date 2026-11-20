using Brisa.Core;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    SimpleWidget CreateSimpleWidget(
        string id,
        Action open,
        Func<DateTimeOffset, SimpleWidget.Face> read,
        bool glyph = false,
        bool meter = false,
        bool clock = false
    ) =>
        new(
            this,
            WidgetCatalog.Find(id)
                ?? throw new InvalidOperationException($"Unknown widget '{id}'."),
            open,
            read,
            glyph,
            meter,
            clock
        );

    void OpenKeyboard()
    {
        try
        {
            DesktopUtilities.Keyboard();
        }
        catch (Exception error)
            when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            BackgroundDiagnostics.Record("desktop-keyboard", error);
            ShowMessage("Teclado", "Windows no ha permitido abrir el teclado en pantalla.");
        }
    }
}
