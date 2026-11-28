using Brisa.Core;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    Action? PageAction(string page) =>
        page switch
        {
            PageIds.Settings => ShowSettings,
            PageIds.LayoutPreferences => ShowLayoutPreferences,
            PageIds.WidgetPreferences => ShowWidgetPreferences,
            PageIds.AppsManager => ShowAppsManager,
            PageIds.Installation => ShowInstallation,
            PageIds.WindowsSettings => ShowWindowsSettings,
            PageIds.Backups => ShowBackupSettings,
            PageIds.Tasks => tasksFeature.ShowTasks,
            PageIds.Calendar => calendarFeature.ShowCalendar,
            PageIds.Claude => () => usageFeature.ShowUsage(PageIds.Claude),
            PageIds.Chatgpt => () => usageFeature.ShowUsage(PageIds.Chatgpt),
            _ => null,
        };

    static string PageLabel(string page) =>
        page switch
        {
            PageIds.Settings => "Preferencias",
            PageIds.LayoutPreferences => "Dock y pantalla",
            PageIds.WidgetPreferences => "Widgets",
            PageIds.AppsManager => "Aplicaciones y carpetas",
            PageIds.Installation => "Instalación y actualizaciones",
            PageIds.WindowsSettings => "Brisa y Windows",
            PageIds.Backups => "Copias y recuperación",
            PageIds.Tasks => "Tareas",
            PageIds.Calendar => "Calendario",
            PageIds.Claude => "Claude",
            PageIds.Chatgpt => "ChatGPT",
            _ => "Preferencias",
        };

    Action? messageReturn;

    void ConfigurePageBack(string id)
    {
        string? parent = PanelNavigation.Parent(id);
        if (id == PageIds.QuotaHistory)
            parent = usageFeature.QuotaHistoryProvider;
        panel?.SetBackNavigation(
            id == PageIds.Message ? messageReturn
                : parent == null ? null
                : PageAction(parent),
            id == PageIds.Message ? "Volver" : "Volver a " + PageLabel(parent ?? PageIds.Settings)
        );
    }
}
