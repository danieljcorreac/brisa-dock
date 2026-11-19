namespace Brisa.Core;

public partial class DockSettings
{
    public int Version { get; set; } = 2;

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<Theme>))]
    public Theme Theme { get; set; } = Theme.Glass;

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<Material>))]
    public Material Material { get; set; } = Material.Auto;
    public double TintStrength { get; set; } = .3;

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<Edge>))]
    public Edge Edge { get; set; } = Edge.Bottom;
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

    [System.Text.Json.Serialization.JsonConverter(typeof(DockSettingConverter<ClaudeSource>))]
    public ClaudeSource ClaudeSource { get; set; } = ClaudeSource.Code;
    public bool ClaudeDesktopDirect { get; set; }
    public string? CodexExecutable { get; set; }
    public List<string> Widgets { get; set; } =
    [
        WidgetIds.Apps,
        WidgetIds.Claude,
        WidgetIds.Chatgpt,
        WidgetIds.System,
        WidgetIds.Battery,
        WidgetIds.Sound,
        WidgetIds.Tasks,
        WidgetIds.Clock,
    ];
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

    public void Normalize()
    {
        Material =
            Material is Material.Solid or Material.Translucent ? Material
            : Theme == Theme.Midnight ? Material.Solid
            : Material.Translucent;
        TintStrength = double.IsFinite(TintStrength) ? Math.Clamp(TintStrength, .1, .8) : .3;
        Scale = double.IsFinite(Scale) ? Math.Clamp(Scale, .75, 1.25) : 1;
        WidgetSpacing = double.IsFinite(WidgetSpacing) ? Math.Clamp(WidgetSpacing, 0, 24) : 4;
        DockPadding = double.IsFinite(DockPadding) ? Math.Clamp(DockPadding, 4, 24) : 12;
        EdgeDistance = double.IsFinite(EdgeDistance) ? Math.Clamp(EdgeDistance, 0, 48) : 12;
        Magnification = double.IsFinite(Magnification) ? Math.Clamp(Magnification, 1, 1.65) : 1.18;
        WidthPercent = WidthPercent is 0 or 50 or 75 or 100 ? WidthPercent : 0;
        IconSize = IconSize is 30 or 38 or 46 ? IconSize : 30;
        TimerSeconds = Math.Clamp(TimerSeconds, 1, 359999);
        TimerPresets = (TimerPresets ?? [])
            .Where(v => v > 0 && v <= 359999)
            .Distinct()
            .Take(8)
            .ToList();
        WorldTimeZone ??= "UTC";
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(WorldTimeZone, out _))
            WorldTimeZone = "UTC";
        Widgets = (Widgets ?? []).Where(id => WidgetCatalog.Find(id) != null).Distinct().ToList();
        Apps = (Apps ?? [])
            .Where(a => a != null && !string.IsNullOrWhiteSpace(a.Target))
            .DistinctBy(a => a.Id)
            .Take(20)
            .ToList();
        AppGroups = Brisa.Core.AppGroups.Normalize(AppGroups, Apps);
        PinnedOrder = PinnedLayout.Normalize(this);
        QuotaHistory = (QuotaHistory ?? [])
            .Where(s =>
                s != null
                && s.Provider is WidgetIds.Claude or WidgetIds.Chatgpt
                && double.IsFinite(s.UsedPercent)
                && s.UsedPercent is >= 0 and <= 100
            )
            .TakeLast(500)
            .ToList();
        QuotaAlertPercent = Math.Clamp(QuotaAlertPercent, 50, 100);
        QuotaAlerted = (QuotaAlerted ?? []).Where(k => k != null).Distinct().TakeLast(100).ToList();
        Tasks = (Tasks ?? []).Where(t => t != null && !string.IsNullOrWhiteSpace(t.Text)).ToList();
        Events = CalendarEvents.Normalize(Events);
        CalendarReminderKeys = (CalendarReminderKeys ?? [])
            .Where(k => !string.IsNullOrWhiteSpace(k))
            .Distinct()
            .TakeLast(2000)
            .ToList();
        Note ??= "";
        Focus = (Focus ?? new()).Normalize();
        QuietStart = Math.Clamp(QuietStart, 0, 23);
        QuietEnd = Math.Clamp(QuietEnd, 0, 23);
        if (
            TimerRemainingSeconds is double remaining
            && (!double.IsFinite(remaining) || remaining < 0 || remaining > 359999)
        )
            TimerRemainingSeconds = null;
        Notes = (Notes ?? [])
            .Where(n => n != null && !string.IsNullOrWhiteSpace(n.Id))
            .DistinctBy(n => n.Id)
            .Take(100)
            .Select(n => n with { Text = n.Text ?? "" })
            .ToList();
        if (Notes.Count == 0 && !string.IsNullOrEmpty(Note))
            Notes.Add(new("legacy-note", Note, DateTimeOffset.Now));
        if (
            WeatherLocation != null
            && (
                !double.IsFinite(WeatherLocation.Latitude)
                || !double.IsFinite(WeatherLocation.Longitude)
                || Math.Abs(WeatherLocation.Latitude) > 90
                || Math.Abs(WeatherLocation.Longitude) > 180
            )
        )
            WeatherLocation = null;
        if (
            WeatherCache != null
            && (
                WeatherCache.Location == null
                || WeatherCache.Reading == null
                || WeatherCache.Location != WeatherLocation
                || !double.IsFinite(WeatherCache.Reading.Temperature)
            )
        )
            WeatherCache = null;
    }
}
