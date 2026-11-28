namespace Brisa.Core;

public partial class DockSettings
{
    public int Version { get; set; } = 2;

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
    public int TimerSeconds { get; set; } = 300;
    public List<int> TimerPresets { get; set; } = [300, 600, 1500];
    public bool TimerSound { get; set; } = true;
    public string? StorageDrive { get; set; }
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

    public void Normalize(TimeProvider? clock = null)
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
        // A zone this computer lacks keeps its saved id: world time shows it as unavailable,
        // and the choice survives a move back to a computer that has the zone.
        if (string.IsNullOrWhiteSpace(WorldTimeZone))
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
            Notes.Add(new("legacy-note", Note, (clock ?? TimeProvider.System).GetLocalNow()));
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
