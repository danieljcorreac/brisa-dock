using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

internal sealed record LiveDockPage(
    string Id,
    string Title,
    string Description,
    UIElement Body,
    Action Refresh,
    bool Wide = false,
    Action? Release = null
);
