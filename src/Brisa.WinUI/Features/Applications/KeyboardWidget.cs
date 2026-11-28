using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

/// <summary>
/// Opens or closes the Windows on-screen keyboard. The tile shows whether it is open (accent
/// glyph and "ABIERTO") from one check when the tile is built and one shortly after each use;
/// it does not poll.
/// </summary>
internal sealed class KeyboardWidget(
    IDockTiles tiles,
    IDockPanels panels,
    WidgetDefinition definition
) : IDockWidget
{
    FontIcon? glyph;
    TextBlock? caption;
    TileDescription? description;
    DispatcherTimer? recheck;
    bool? shown;

    public string Id => definition.Id;

    // Nothing changes on a schedule; explicit refreshes still run.
    public TimeSpan TickInterval => TimeSpan.MaxValue;

    public FrameworkElement BuildTile(Action openPanel)
    {
        shown = null;
        var content = new CaptionedTile(definition, spacedCaption: false);
        glyph = Ui.Glyph(definition.Glyph, 23);
        content.Face.Children.Add(glyph);
        caption = content.Caption;
        var tile = tiles.Tile(content.Body, definition.Name, openPanel, definition.Width);
        description = new TileDescription(tile);
        Show(DesktopUtilities.KeyboardOpen);
        return tile;
    }

    void Show(bool open)
    {
        if (shown == open || glyph == null || caption == null || description == null)
            return;
        shown = open;
        glyph.Foreground = Ui.TextBrush(open ? Ui.Accent : Ui.TextColor);
        caption.Text = open ? "ABIERTO" : "TECLADO";
        description.Set(
            open
                ? "Teclado en pantalla abierto. Úsalo de nuevo para cerrarlo."
                : "Abre o cierra el teclado en pantalla de Windows."
        );
    }

    public void Tick(DateTimeOffset now) { }

    public void OpenPanel()
    {
        try
        {
            DesktopUtilities.Keyboard();
        }
        catch (Exception error)
            when (error is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            BackgroundDiagnostics.Record("desktop-keyboard", error);
            panels.ShowMessage(
                "Teclado",
                "Windows no ha permitido abrir o cerrar el teclado en pantalla."
            );
            return;
        }
        // The keyboard window appears or closes shortly after the request: look once.
        if (recheck == null)
        {
            recheck = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(900) };
            recheck.Tick += (_, _) =>
            {
                recheck?.Stop();
                Show(DesktopUtilities.KeyboardOpen);
            };
        }
        recheck.Stop();
        recheck.Start();
    }

    public void Deactivate()
    {
        recheck?.Stop();
        glyph = null;
        caption = null;
        description = null;
    }

    public void Dispose() => Deactivate();
}
