using Brisa.Core;
using Microsoft.UI.Xaml;

namespace Brisa.WinUI;

/// <summary>Dock-integrated application tile services owned by the host window.</summary>
internal interface IDockApplications
{
    FrameworkElement BuildAppsTile();
    void ShowAppsManager();
    void StartWindowChanges();
    void StopWindowChanges();
}

internal sealed class AppsWidget(IDockApplications apps) : IDockWidget
{
    public string Id => WidgetIds.Apps;

    public FrameworkElement BuildTile(Action openPanel) => apps.BuildAppsTile();

    public void OpenPanel() => apps.ShowAppsManager();

    public void Tick(DateTimeOffset now) { }

    public void Activate() => apps.StartWindowChanges();

    public void Deactivate() => apps.StopWindowChanges();

    public void Dispose() => Deactivate();
}

internal sealed class ApplicationsModule(
    IDockApplications apps,
    IDockTiles tiles,
    IDockPanels panels,
    Func<LocalUtilitiesFeature> utilities,
    Func<SystemMetricsFeature> metrics
) : IWidgetModule
{
    public void Register(WidgetRegistry registry)
    {
        registry.Add(ApplicationWidgets.Apps, _ => new AppsWidget(apps));
        registry.Add(ApplicationWidgets.Search, definition => new SimpleWidget(
            tiles,
            definition,
            () => utilities().ShowSearch(),
            _ =>
                new(
                    "",
                    "BUSCAR",
                    Description: "Busca en la web o abre una carpeta, un archivo o una dirección."
                ),
            glyph: true
        ));
        registry.Add(ApplicationWidgets.RecycleBin, _ => new RecycleBinWidget(metrics()));
        registry.Add(ApplicationWidgets.Keyboard, definition => new KeyboardWidget(
            tiles,
            panels,
            definition
        ));
    }
}
