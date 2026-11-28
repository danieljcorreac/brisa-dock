using Brisa.Core;

namespace Brisa.WinUI;

internal sealed class UsageData
{
    readonly IDockSettings preferences;
    readonly IDockNotifications notifications;
    readonly IDockWork work;
    readonly string directoryPath;
    readonly TimeProvider time;
    readonly ClaudeDesktopDirectProvider claudeDirect;
    DockSettings settings => preferences.Settings;

    public event Action? CodexLoading;
    public event Action? ReadingsChanged;

    public UsageData(
        IDockSettings preferences,
        IDockNotifications notifications,
        IDockWork work,
        string directoryPath,
        TimeProvider time
    )
    {
        this.preferences = preferences;
        this.notifications = notifications;
        this.work = work;
        this.directoryPath = directoryPath;
        this.time = time;
        claudeDirect = new(
            null,
            () => Brisa.Platform.ClaudeDesktopSessionReader.Read(time),
            time.GetLocalNow
        );
        usage[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "Conecta tu plan");
        usage[WidgetIds.Chatgpt] = UsageSnapshot.Empty(WidgetIds.Chatgpt, "Conecta tu plan");
    }

    public UsageSnapshot this[string id]
    {
        get => usage[id];
        set => usage[id] = value;
    }

    public void ResetPoll() => lastAiPoll = DateTimeOffset.MinValue;

    public void Poll()
    {
        UpdateFileWatcher();
        // Without an active quota tile no provider is due; skip scheduling an empty refresh.
        if (
            !IncludesProvider(WidgetIds.Claude, null, false)
            && !IncludesProvider(WidgetIds.Chatgpt, null, false)
        )
            return;
        if (time.GetLocalNow() - lastAiPoll > TimeSpan.FromSeconds(5))
            work.RunBackground("usage", _ => RefreshAsync());
    }

    ClaudeCacheWatcher? fileWatcher;
    DateTimeOffset retryWatchingAt;
    DateTimeOffset lastFileRead;
    long lastFileVersion;

    void UpdateFileWatcher()
    {
        if (
            LaunchOptions.Current.ReviewFixtures
            || work.Closing
            || settings.ClaudeSource != ClaudeSource.Code
            || !IncludesProvider(WidgetIds.Claude, null, false)
        )
        {
            StopWatching();
            return;
        }
        var now = time.GetLocalNow();
        if (fileWatcher?.Failure is { } failure)
        {
            BackgroundDiagnostics.Record("claude-cache-watch", failure);
            StopWatching();
            retryWatchingAt = now.AddSeconds(45);
        }
        if (fileWatcher != null || now < retryWatchingAt)
            return;
        try
        {
            fileWatcher = new ClaudeCacheWatcher(directoryPath);
            lastFileVersion = -1;
        }
        catch (Exception e)
            when (e is IOException or ArgumentException or UnauthorizedAccessException)
        {
            BackgroundDiagnostics.Record("claude-cache-watch", e);
            retryWatchingAt = now.AddSeconds(45);
        }
    }

    public void StopWatching()
    {
        fileWatcher?.Dispose();
        fileWatcher = null;
    }

    readonly UsagePollSchedule usageSchedule = new();
    readonly Dictionary<string, UsageSnapshot> usage = [];
    readonly SemaphoreSlim usageGate = new(1, 1);
    DateTimeOffset lastAiPoll = DateTimeOffset.MinValue;

    public async Task RefreshAsync(bool force = false, string? provider = null)
    {
        if (LaunchOptions.Current.ReviewFixtures)
        {
            lastAiPoll = time.GetLocalNow();
            return;
        }
        if (work.Closing || !await usageGate.WaitAsync(0))
            return;
        try
        {
            lastAiPoll = time.GetLocalNow();
            bool changed = false;
            if (IncludesProvider(WidgetIds.Claude, provider, force))
            {
                ClaudeSource source = settings.ClaudeSource;
                bool direct = settings.ClaudeDesktopDirect;
                string key = "claude:" + source + ":" + direct;
                var watcher = source == ClaudeSource.Code ? fileWatcher : null;
                long version = watcher?.Version ?? 0;
                var now = time.GetLocalNow();
                if (source == ClaudeSource.Off)
                {
                    if (usage[WidgetIds.Claude].State != ConnectionState.Disconnected)
                    {
                        usage[WidgetIds.Claude] = UsageSnapshot.Empty(
                            WidgetIds.Claude,
                            "Lectura de Claude desactivada."
                        );
                        changed = true;
                    }
                }
                else if (
                    (
                        force
                        || watcher == null
                        || version != lastFileVersion
                        || now - lastFileRead >= TimeSpan.FromSeconds(45)
                    )
                    && usageSchedule.TryStart(
                        key,
                        now,
                        TimeSpan.FromSeconds(source == ClaudeSource.Desktop && direct ? 300 : 30),
                        force
                    )
                )
                {
                    try
                    {
                        if (watcher != null)
                        {
                            lastFileVersion = version;
                            lastFileRead = now;
                        }
                        var claude = source switch
                        {
                            ClaudeSource.Desktop when direct => await claudeDirect.RefreshAsync(
                                work.Lifetime
                            ),
                            ClaudeSource.Desktop => await new ClaudeDesktopProvider(
                                clock: time
                            ).RefreshAsync(work.Lifetime),
                            _ => await new ClaudeFileProvider(directoryPath, time).RefreshAsync(
                                work.Lifetime
                            ),
                        };
                        if (source == ClaudeSource.Desktop && direct)
                            usageSchedule.SetAutomaticDue(key, claudeDirect.NextAttemptAt);
                        if (
                            source == settings.ClaudeSource
                            && direct == settings.ClaudeDesktopDirect
                        )
                        {
                            usage[WidgetIds.Claude] = claude;
                            changed = true;
                        }
                        else
                            lastAiPoll = DateTimeOffset.MinValue;
                    }
                    finally
                    {
                        usageSchedule.Complete(key);
                    }
                }
            }
            string codexKey = "chatgpt:" + settings.CodexExecutable;
            if (
                settings.CodexEnabled
                && IncludesProvider(WidgetIds.Chatgpt, provider, force)
                && usageSchedule.TryStart(
                    codexKey,
                    time.GetLocalNow(),
                    TimeSpan.FromMinutes(5),
                    force
                )
            )
            {
                string? executable = settings.CodexExecutable;
                try
                {
                    usage[WidgetIds.Chatgpt] = usage[WidgetIds.Chatgpt] with
                    {
                        State = ConnectionState.Loading,
                        Message = "",
                        Notice = UsageNotice.CodexLoading,
                    };
                    CodexLoading?.Invoke();
                    var result = await new CodexUsageProvider(executable, time).RefreshAsync(
                        work.Lifetime
                    );
                    if (settings.CodexEnabled && settings.CodexExecutable == executable)
                    {
                        usage[WidgetIds.Chatgpt] = result;
                        changed = true;
                    }
                }
                finally
                {
                    usageSchedule.Complete(codexKey);
                }
            }
            if (work.Closing || !changed)
                return;
            RecordUsage();
            ReadingsChanged?.Invoke();
        }
        catch (OperationCanceledException) { }
        finally
        {
            usageGate.Release();
        }
    }

    bool IncludesProvider(string id, string? requested, bool manual) =>
        UsageRefreshPolicy.IncludesProvider(
            id,
            requested,
            work.IsWidgetActive(id),
            work.IsWidgetActive(WidgetIds.AiLimits),
            manual
        );

    void RecordUsage()
    {
        bool changed = false;
        var now = time.GetLocalNow();
        foreach (var snapshot in usage.Values)
        {
            changed |= UsageHistory.Append(settings.QuotaHistory, snapshot, now);
            if (!settings.QuotaAlerts || notifications.QuietNow || !notifications.TrayActive)
                continue;
            foreach (
                var (window, key) in UsageHistory.PendingAlerts(
                    snapshot,
                    now,
                    settings.QuotaAlertPercent,
                    settings.QuotaAlerted
                )
            )
            {
                if (
                    !notifications.Notify(
                        "Cuota de "
                            + (snapshot.ProviderId == WidgetIds.Claude ? "Claude" : "Codex"),
                        $"{window.Label}: {window.UsedPercent:0}% utilizado."
                    )
                )
                    continue;
                settings.QuotaAlerted.Add(key);
                changed = true;
            }
        }
        if (settings.QuotaAlerted.Count > 100)
            settings.QuotaAlerted.RemoveRange(0, settings.QuotaAlerted.Count - 100);
        if (changed)
            preferences.Save();
    }
}
