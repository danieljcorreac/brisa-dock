using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

/// <summary>
/// Live description of a dock tile: the accessible name stays the widget name, while the
/// current reading ("CPU 34 %") goes to the help text and, when hover names are enabled, to the
/// tooltip. Both are written only when the composed text changes.
/// </summary>
internal sealed class TileDescription(Button tile)
{
    string? text;

    public void Set(string value)
    {
        if (text == value)
            return;
        text = value;
        AutomationProperties.SetHelpText(tile, value);
        if (Ui.HoverNames)
            ToolTipService.SetToolTip(tile, value);
    }
}
