using Brisa.Core;

namespace Brisa.Tests;

// The serialized settings shape from v0.17.7 (d5ae365465bf96cf17e7fef49cb928e5cb7b7efa).
internal sealed class DockSettings0177
{
    public int Version { get; set; } = 2;
    public string Theme { get; set; } = "glass";
    public string Material { get; set; } = "auto";
    public double TintStrength { get; set; } = .3;
    public string Edge { get; set; } = "bottom";
    public string? MonitorId { get; set; }
    public double Scale { get; set; } = 1;
    public bool AlwaysOnTop { get; set; } = true;
    public bool ReducedMotion { get; set; }
    public bool TrayIcon { get; set; } = true;
    public bool GlobalShortcuts { get; set; }
    public bool CheckForUpdates { get; set; } = true;
    public DateTimeOffset? LastUpdateCheck { get; set; }
    public string? NotifiedUpdateVersion { get; set; }
    public bool AutoHide { get; set; }
    public bool ReserveSpace { get; set; }
    public bool FollowSystemAccessibility { get; set; } = true;
    public bool HideInFullscreen { get; set; } = true;
    public bool KeepOnDesktop { get; set; } = true;
    public bool DockLocked { get; set; }
    public bool Clock12Hour { get; set; }
    public bool ClockSeconds { get; set; }
    public double WidgetSpacing { get; set; } = 4;
    public double DockPadding { get; set; } = 12;
    public double EdgeDistance { get; set; } = 12;
    public int WidthPercent { get; set; }
    public double Magnification { get; set; } = 1.18;
    public int IconSize { get; set; } = 30;
    public bool ShowRunningApps { get; set; } = true;
    public bool AppCards { get; set; }
    public bool HoverNames { get; set; } = true;
    public string WorldTimeZone { get; set; } = "UTC";
    public int TimerSeconds { get; set; } = 300;
    public List<int> TimerPresets { get; set; } = [300, 600, 1500];
    public bool TimerSound { get; set; } = true;
    public string? StorageDrive { get; set; }
    public bool CodexEnabled { get; set; }
    public string ClaudeSource { get; set; } = "code";
    public bool ClaudeDesktopDirect { get; set; }
    public string? CodexExecutable { get; set; }
    public List<string> Widgets { get; set; } =
    ["apps", "claude", "chatgpt", "system", "battery", "sound", "tasks", "clock"];
    public List<AppShortcut> Apps { get; set; } =
    [
        new("files", "Archivos", "explorer.exe"),
        new("browser", "Navegador", "https://www.bing.com"),
        new("calculator", "Calculadora", "calc.exe"),
    ];
    public List<AppGroup> AppGroups { get; set; } = [];
    public List<string> PinnedOrder { get; set; } = [];
    public List<TodoItem> Tasks { get; set; } = [];
    public List<CalendarEvent> Events { get; set; } = [];
    public List<string> CalendarReminderKeys { get; set; } = [];
    public FocusOptions Focus { get; set; } = new();
    public FocusCheckpoint? FocusState { get; set; }
    public double? TimerRemainingSeconds { get; set; }
    public bool QuietHours { get; set; }
    public int QuietStart { get; set; } = 22;
    public int QuietEnd { get; set; } = 8;
    public List<NoteItem> Notes { get; set; } = [];
    public string Note { get; set; } = "";
    public WeatherLocation? WeatherLocation { get; set; }
    public WeatherCache? WeatherCache { get; set; }
    public List<QuotaSample> QuotaHistory { get; set; } = [];
    public bool QuotaAlerts { get; set; }
    public int QuotaAlertPercent { get; set; } = 85;
    public List<string> QuotaAlerted { get; set; } = [];
}
