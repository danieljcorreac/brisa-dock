namespace Brisa.Core;

public static class PageIds
{
    public const string Appearance = "appearance";
    public const string LayoutPreferences = "layout-preferences";
    public const string WidgetPreferences = "widget-preferences";
    public const string AppsManager = "apps-manager";
    public const string WindowsSettings = "windows-settings";
    public const string Installation = "installation";
    public const string Backups = "backups";
    public const string Accessibility = "accessibility";
    public const string Settings = "settings";
    public const string DockSettings = "dock-settings";
    public const string Gallery = "gallery";
    public const string Order = "order";
    public const string InstalledApps = "installed-apps";
    public const string ShortcutEditor = "shortcut-editor";
    public const string AppGroup = "app-group";
    public const string GroupEditor = "group-editor";
    public const string AppWindows = "app-windows";
    public const string RecentDocuments = "recent-documents";
    public const string UpdatePreview = "update-preview";
    public const string RestoreVersion = "restore-version";
    public const string Health = "health";
    public const string BackupPreview = "backup-preview";
    public const string BackupRecovery = "backup-recovery";
    public const string TaskEditor = "task-editor";
    public const string EventEditor = "event-editor";
    public const string CalendarSeries = "calendar-series";
    public const string CalendarExceptions = "calendar-exceptions";
    public const string EventArchive = "event-archive";
    public const string CalendarImport = "calendar-import";
    public const string Calendar = "calendar";
    public const string ClaudeSetup = "claude-setup";
    public const string ClaudeDirectConsent = "claude-direct-consent";
    public const string FolderStackPrefix = "folder-stack-";
    public const string Message = "message";
    public const string UsageHistory = "usage-history";
    public const string System = WidgetIds.System;
    public const string Tasks = WidgetIds.Tasks;
    public const string Timer = WidgetIds.Timer;
    public const string Stopwatch = WidgetIds.Stopwatch;
    public const string Focus = WidgetIds.Focus;
    public const string Weather = WidgetIds.Weather;
    public const string Music = WidgetIds.Music;
    public const string Sound = WidgetIds.Sound;
    public const string Notes = WidgetIds.Notes;
    public const string Battery = WidgetIds.Battery;
    public const string WorldTime = WidgetIds.WorldTime;
    public const string Storage = WidgetIds.Storage;
    public const string Network = WidgetIds.Network;
    public const string Search = WidgetIds.Search;
    public const string RecycleBin = WidgetIds.RecycleBin;
    public const string Claude = WidgetIds.Claude;
    public const string Chatgpt = WidgetIds.Chatgpt;
    public const string AiLimits = WidgetIds.AiLimits;

    public static string DisplayTitle(string id, string title) =>
        id switch
        {
            System => "Sistema",
            Tasks => "Tareas",
            Calendar => "Calendario",
            Timer => "Temporizador",
            Stopwatch => "Cronómetro",
            Focus => "Foco",
            Weather => "Tiempo",
            Music => "Reproducción",
            Sound => "Sonido",
            Notes => "Notas",
            Battery => "Batería",
            WorldTime => "Hora mundial",
            Storage => "Almacenamiento",
            Network => "Red",
            Search => "Buscar",
            RecycleBin => "Papelera",
            _ => title,
        };
}
