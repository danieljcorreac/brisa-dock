namespace Brisa.Core;

public static class PanelNavigation
{
    public static string? Parent(string page) =>
        page switch
        {
            PageIds.Appearance
            or PageIds.LayoutPreferences
            or PageIds.WidgetPreferences
            or PageIds.AppsManager
            or PageIds.WindowsSettings
            or PageIds.Installation
            or PageIds.Backups
            or PageIds.Accessibility => PageIds.Settings,
            PageIds.DockSettings => PageIds.LayoutPreferences,
            PageIds.Gallery or PageIds.Order => PageIds.WidgetPreferences,
            PageIds.InstalledApps
            or PageIds.ShortcutEditor
            or PageIds.AppGroup
            or PageIds.GroupEditor
            or PageIds.AppWindows
            or PageIds.RecentDocuments => PageIds.AppsManager,
            PageIds.UpdatePreview or PageIds.RestoreVersion => PageIds.Installation,
            PageIds.Health => PageIds.WindowsSettings,
            PageIds.BackupPreview or PageIds.BackupRecovery => PageIds.Backups,
            PageIds.TaskEditor => PageIds.Tasks,
            PageIds.EventEditor
            or PageIds.CalendarSeries
            or PageIds.CalendarExceptions
            or PageIds.EventArchive
            or PageIds.CalendarImport => PageIds.Calendar,
            PageIds.ClaudeSetup or PageIds.ClaudeDirectConsent => PageIds.Claude,
            _ when page.StartsWith(PageIds.FolderStackPrefix, StringComparison.Ordinal) =>
                PageIds.AppsManager,
            _ => null,
        };
}
