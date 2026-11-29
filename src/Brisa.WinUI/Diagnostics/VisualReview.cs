using Brisa.Core;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    void OpenReviewPage()
    {
        var options = LaunchOptions.Current;
        if (!options.CheckVisual)
            return;
        Action? page =
            options.Has("--review-appearance") ? ShowAppearance
            : options.Has("--review-claude") ? () => usageFeature.ShowUsage(WidgetIds.Claude)
            : options.Has("--review-backups") ? ShowBackupSettings
            : options.Has("--review-app-manager") ? ShowAppsManager
            : options.Has("--review-apps") ? appLibrary.ShowInstalledApps
            : options.Has("--review-app-windows")
                ? () =>
                    _ = ((App)Microsoft.UI.Xaml.Application.Current).RunUiActionAsync(
                        ReviewAppWindowAsync
                    )
            : options.Has("--review-windows") ? ShowWindowsSettings
            : options.Has("--review-accessibility") ? ShowAccessibilityPreferences
            : options.Has("--review-installation") ? ShowInstallation
            : options.Has("--review-health") ? ShowHealth
            : null;
        if (page != null)
            DispatcherQueue.TryEnqueue(() => page());
    }

    // Isolated manual QA only: never reachable in the normal application.
    async Task ReviewAppWindowAsync()
    {
        if (!LaunchOptions.Current.CheckVisual)
            return;
        var shortcut = settings.Apps.FirstOrDefault();
        if (shortcut == null)
            return;
        var windows = await Task.Run(DesktopWindows.Read);
        if (closing)
            return;
        var app = RunningApps.ForTarget(ShortcutIdentity.Resolve(shortcut.Target), windows);
        if (app != null)
            ShowAppWindows(app, shortcut.Target);
    }

    int reviewIndex = -1;
    Action[]? reviewPages;
    bool ReviewFixtures => LaunchOptions.Current.ReviewFixtures;

    /// <summary>World time fixture zone: UTC−10, behind every European and American date.</summary>
    const string ReviewYesterdayZone = "Hawaiian Standard Time";

    /// <summary>
    /// The dock's clock. Only <c>--review-world-yesterday</c> (with review fixtures) shifts it:
    /// it starts at 07:30 UTC on today's UTC date and keeps running, so the world time fixture
    /// zone is at 21:30 of the previous day while the local date is today for local offsets
    /// from UTC−07:30 to UTC+14:00.
    /// </summary>
    static TimeProvider CreateClock()
    {
        var options = LaunchOptions.Current;
        if (!options.ReviewFixtures || !options.Has("--review-world-yesterday"))
            return TimeProvider.System;
        var today = TimeProvider.System.GetUtcNow().UtcDateTime.Date;
        return ShiftedClock.StartingAt(
            TimeProvider.System,
            new DateTimeOffset(today.AddHours(7.5), TimeSpan.Zero)
        );
    }

    void SetReviewQuotas()
    {
        if (!ReviewFixtures)
            return;
        var now = clock.GetLocalNow();
        usageFeature[WidgetIds.Claude] = new(
            WidgetIds.Claude,
            ConnectionState.Connected,
            "Datos de ejemplo",
            "Revisión visual · datos de ejemplo",
            now,
            [
                new(QuotaWindows.ShortSession, 67, now.AddHours(2), 300),
                new(QuotaWindows.Week, 73, now.AddDays(3), 10080),
                new(QuotaWindows.Fable, 26, now.AddDays(3), 10080),
            ]
        );
        usageFeature[WidgetIds.Chatgpt] = new(
            WidgetIds.Chatgpt,
            ConnectionState.Connected,
            "Datos de ejemplo",
            "Revisión visual · datos de ejemplo",
            now,
            [
                new(QuotaWindows.ShortSession, 35, now.AddHours(2), 300),
                new(QuotaWindows.Week, 100, now.AddDays(3), 10080),
            ]
        );
        // The connected sample stands for a connected Codex, so its panel offers the same
        // actions a real connection does. Review fixtures never query a provider.
        settings.CodexEnabled = true;
        var options = LaunchOptions.Current;
        if (options.Has("--review-docs"))
        {
            settings.Theme = options.Has("--review-light") ? Theme.Light : Theme.Glass;
            settings.Material = Material.Solid;
            settings.Scale = 1;
            settings.IconSize = 30;
            settings.TrayIcon = false;
            settings.GlobalShortcuts = false;
            settings.ReserveSpace = false;
            settings.ShowRunningApps = false;
            settings.MonitorId = null;
            settings.WeatherLocation = null;
            settings.Widgets =
            [
                WidgetIds.Apps,
                WidgetIds.Claude,
                WidgetIds.Chatgpt,
                WidgetIds.Tasks,
                WidgetIds.Sound,
                WidgetIds.Cpu,
                WidgetIds.Ram,
                WidgetIds.Clock,
            ];
            settings.Apps =
            [
                new("demo-files", "Explorador de archivos", "explorer.exe"),
                new("demo-calc", "Calculadora", "calc.exe"),
            ];
            settings.AppGroups = [];
            settings.PinnedOrder = ["app:demo-files", "app:demo-calc"];
            settings.Tasks =
            [
                new("demo-one", "Preparar la semana", true),
                new("demo-two", "Revisar las ideas del proyecto"),
                new("demo-three", "Organizar el escritorio"),
            ];
            settings.Notes = [new("demo-note", "Ideas, notas y pequeños recordatorios.", now)];
            ApplyPreferences();
        }
        // A failed check keeps the previous reading with its own time, as the providers do: the
        // kept reading is older than the check that failed.
        if (options.Has("--review-usage-error"))
            usageFeature[WidgetIds.Claude] = usageFeature[WidgetIds.Claude] with
            {
                State = ConnectionState.Error,
                Message =
                    "Fallo de conexión simulado. Se conserva la última lectura, sin actualizar.",
                UpdatedAt = now.AddMinutes(-12),
            };
        if (options.Has("--review-usage-expired"))
            usageFeature[WidgetIds.Claude] = usageFeature[WidgetIds.Claude] with
            {
                UpdatedAt = now.AddMinutes(-20),
            };
        if (options.Has("--review-usage-empty"))
            usageFeature[WidgetIds.Claude] = new(
                WidgetIds.Claude,
                ConnectionState.Unavailable,
                "Claude no ha facilitado porcentajes de cuota. Datos de ejemplo.",
                "Revisión visual",
                now,
                []
            );
        // Fixture-only states that no provider is asked for: a query under way with an old
        // reading (Claude) and without one (Codex), an aged reading, a missing bridge and a
        // missing Codex executable.
        if (options.Has("--review-usage-loading"))
        {
            usageFeature[WidgetIds.Claude] = usageFeature[WidgetIds.Claude] with
            {
                State = ConnectionState.Loading,
                UpdatedAt = now.AddMinutes(-40),
            };
            settings.CodexEnabled = true;
            usageFeature[WidgetIds.Chatgpt] = new(
                WidgetIds.Chatgpt,
                ConnectionState.Loading,
                "",
                "",
                null,
                []
            )
            {
                Notice = UsageNotice.CodexLoading,
            };
        }
        // A Claude connection that got no reading within its deadline (no provider is asked).
        if (options.Has("--review-usage-delayed"))
            usageFeature[WidgetIds.Claude] = ClaudeConnection.NoReading(ClaudeSource.Code);
        if (options.Has("--review-usage-stale"))
            usageFeature[WidgetIds.Chatgpt] = usageFeature[WidgetIds.Chatgpt] with
            {
                UpdatedAt = now.AddMinutes(-18),
            };
        if (options.Has("--review-usage-missing"))
        {
            usageFeature[WidgetIds.Claude] = UsageSnapshot.Empty(
                WidgetIds.Claude,
                UsageNotice.CodeBridgeMissing
            );
            settings.CodexEnabled = true;
            usageFeature[WidgetIds.Chatgpt] = new(
                WidgetIds.Chatgpt,
                ConnectionState.Error,
                "",
                "Codex app-server",
                null,
                []
            )
            {
                Notice = UsageNotice.CodexExecutableMissing,
            };
        }
        SetReviewWeather(now);
        if (options.Has("--review-world-yesterday"))
            settings.WorldTimeZone = ReviewYesterdayZone;
        settings.QuotaHistory.Clear();
        foreach (var provider in new[] { WidgetIds.Claude, WidgetIds.Chatgpt })
        foreach (var window in new[] { QuotaWindows.ShortSession, QuotaWindows.Week })
            for (int i = 0; i < 12; i++)
                settings.QuotaHistory.Add(
                    new(
                        provider,
                        window,
                        15 + i * 5,
                        now.AddMinutes(-110 + i * 10),
                        now.AddDays(3),
                        "Revisión visual"
                    )
                );
    }

    void NextVisualReview()
    {
        if (!ReviewFixtures || closing)
            return;
        reviewPages ??=
        [
            ShowAppsManager,
            () => usageFeature.ShowUsage(WidgetIds.Claude),
            () => usageFeature.ShowUsage(WidgetIds.Chatgpt),
            metrics.ShowSystem,
            metrics.ShowBattery,
            soundFeature.OpenPanel,
            calendarFeature.ShowCalendar,
            tasksFeature.ShowTasks,
            notesFeature.ShowNotes,
            sessions.ShowFocus,
            mediaFeature.OpenPanel,
            weatherFeature.OpenPanel,
            usageFeature.ShowAggregateUsage,
            sessions.ShowTimer,
            sessions.ShowStopwatch,
            () => localUtilities.ShowProgress(WidgetIds.DayProgress),
            () => localUtilities.ShowProgress(WidgetIds.MonthProgress),
            () => localUtilities.ShowProgress(WidgetIds.YearProgress),
            calendarFeature.ShowCalendar,
            calendarFeature.ShowCalendar,
            localUtilities.ShowWorldTime,
            metrics.ShowStorage,
            metrics.ShowNetwork,
            localUtilities.ShowSearch,
            metrics.ShowRecycleBin,
            () =>
                ShowMessage(
                    "Teclado en pantalla",
                    "Este acceso abre el teclado de Windows. No tiene un panel propio de Brisa."
                ),
            metrics.ShowSystem,
            metrics.ShowSystem,
            ShowSettings,
            ShowAppearance,
            ShowLayoutPreferences,
            ShowDockSettings,
            ShowWidgetPreferences,
            ShowGallery,
            ShowOrder,
            ShowWindowsSettings,
            ShowBackupSettings,
            ShowRecoveryBackups,
            ShowAccessibilityPreferences,
            () => tasksFeature.ShowTaskEditor(settings.Tasks[0].Id),
            () => calendarFeature.ShowEventEditor(null),
            calendarFeature.ShowCalendarSeries,
            calendarFeature.ShowArchivedEvents,
            () => ShowGroupEditor(null),
            usageFeature.ShowClaudeDirectConsent,
            usageFeature.ShowClaudeSetup,
            () => usageFeature.ShowUsageHistory(WidgetIds.Claude),
            () => usageFeature.ShowUsageHistory(WidgetIds.Chatgpt),
            () => appLibrary.ShowFolderStack(store.DirectoryPath),
            () => appLibrary.ShowRecentDocuments("Archivos de ejemplo", null, null),
            () =>
                ShowBackupPreview(
                    SettingsBackup.Read(SettingsBackup.Export(settings)),
                    "Copia de ejemplo"
                ),
            () =>
                ShowMessage(
                    "Sin resultados",
                    "No hay elementos disponibles. Puedes volver a intentarlo desde el widget."
                ),
            ReviewPopulatedWeather,
            ReviewGroup,
            () => ShowGroupEditor("review-group"),
            ReviewSeries,
            () => calendarFeature.ShowOccurrenceChanges("review-series"),
            ReviewOccurrence,
            calendarFeature.ShowArchivedEvents,
        ];
        reviewIndex = (reviewIndex + 1) % reviewPages.Length;
        activeAnchor = null;
        reviewPages[reviewIndex]();
        Title = $"Brisa · Prueba visual {reviewIndex + 1}/{reviewPages.Length}";
    }

    /// <summary>
    /// Weather fixtures for a chosen city without any Open-Meteo request: a first reading under
    /// way, a fresh reading, or one 45 minutes old (stale after 30).
    /// </summary>
    void SetReviewWeather(DateTimeOffset now)
    {
        var options = LaunchOptions.Current;
        bool pending = options.Has("--review-weather-pending");
        bool stale = options.Has("--review-weather-stale");
        if (!pending && !stale && !options.Has("--review-weather"))
            return;
        settings.WeatherLocation = new("Valencia", "España", 39.47, -0.38);
        settings.WeatherCache = null;
        weatherFeature.SetFixture(
            pending ? null : new(18, 12, 22, 2, true, stale ? now.AddMinutes(-45) : now),
            pending
        );
    }

    void ReviewPopulatedWeather()
    {
        settings.WeatherLocation = new("Ciudad de ejemplo", "Revisión visual", 0, 0);
        weatherFeature.SetFixture(new(18, 12, 22, 2, true, clock.GetLocalNow()));
        weatherFeature.OpenPanel();
    }

    void ReviewGroup()
    {
        if (!settings.Apps.Any(a => a.Id == "review-folder"))
            settings.Apps.Add(
                new("review-folder", "Carpeta de ejemplo", store.DirectoryPath, true)
            );
        if (!settings.AppGroups.Any(g => g.Id == "review-group"))
            settings.AppGroups.Add(new("review-group", "Trabajo y proyectos", ["review-folder"]));
        ShowAppGroup("review-group");
    }

    void ReviewSeries()
    {
        var start = DateTimeOffset.Now.AddHours(2);
        var end = start.AddHours(1);
        string Stamp(DateTimeOffset value) => value.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'");
        string ics =
            $"BEGIN:VCALENDAR\r\nVERSION:2.0\r\nPRODID:-//Brisa//QA//ES\r\nBEGIN:VEVENT\r\nUID:review-series\r\nDTSTART:{Stamp(start)}\r\nDTEND:{Stamp(end)}\r\nSUMMARY:Revisión semanal\r\nRRULE:FREQ=WEEKLY;COUNT=4\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";
        settings.Events.RemoveAll(e => e.Id is "review-series" or "review-archived");
        settings.Events.Add(
            new("review-series", "Revisión semanal", start, end, RecurrenceIcs: ics)
        );
        settings.Events.Add(
            new(
                "review-archived",
                "Evento archivado de ejemplo",
                start.AddDays(-1),
                end.AddDays(-1),
                Archived: true
            )
        );
        calendarFeature.ShowCalendarSeries();
    }

    void ReviewOccurrence()
    {
        var occurrence = CalendarSchedule
            .Between(
                settings.Events.Where(e => e.Id == "review-series"),
                DateTimeOffset.Now,
                DateTimeOffset.Now.AddDays(1)
            )
            .FirstOrDefault();
        if (occurrence != null)
            calendarFeature.ShowEventEditor("review-series", occurrence);
    }
}
