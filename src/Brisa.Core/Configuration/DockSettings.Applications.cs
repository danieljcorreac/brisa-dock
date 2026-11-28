namespace Brisa.Core;

public partial class DockSettings
{
    public List<AppShortcut> Apps { get; set; } =
    [
        new("files", "Archivos", "explorer.exe"),
        new("browser", "Navegador", "https://www.bing.com"),
        new("calculator", "Calculadora", "calc.exe"),
    ];
    public List<AppGroup> AppGroups { get; set; } = [];
    public List<string> PinnedOrder { get; set; } = [];
}
