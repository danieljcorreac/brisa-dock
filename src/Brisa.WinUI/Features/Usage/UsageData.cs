using Brisa.Core;

namespace Brisa.WinUI;

internal sealed class UsageData : IDisposable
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
        // Not read yet: the views describe this state from the connection settings.
        usage[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "");
        usage[WidgetIds.Chatgpt] = UsageSnapshot.Empty(WidgetIds.Chatgpt, "");
    }

    public UsageSnapshot this[string id]
    {
        get => usage[id];
        set => usage[id] = value;
    }

    public void ResetPoll() => lastAiPoll = DateTimeOffset.MinValue;

    // A Claude connection (connect, source change or consent) waiting for its first reading.
    DateTimeOffset? claudeConnectStarted;
    DateTimeOffset lastConnectCheck;

    /// <summary>Whether a Claude connection is waiting for its first reading.</summary>
    public bool ClaudeConnectWaiting => claudeConnectStarted != null;

    /// <summary>
    /// Marks Claude as connecting: the views show "Consultando…" instead of a pending state,
    /// and <see cref="Poll"/> makes sure that either a reading arrives or, after
    /// <see cref="ClaudeConnection.ReadingDeadline"/>, the reason is shown. Review fixtures never
    /// query a provider, so they say so at once instead.
    /// </summary>
    public void BeginClaudeConnect()
    {
        if (LaunchOptions.Current.ReviewFixtures)
        {
            claudeConnectStarted = null;
            usage[WidgetIds.Claude] = UsageSnapshot.Empty(
                WidgetIds.Claude,
                UsageNotice.ReviewNotQueried
            );
            return;
        }
        claudeConnectStarted = time.GetLocalNow();
        lastConnectCheck = DateTimeOffset.MinValue;
        if (usage[WidgetIds.Claude].Windows.Count == 0)
            usage[WidgetIds.Claude] = UsageSnapshot.Empty(WidgetIds.Claude, "") with
            {
                State = ConnectionState.Loading,
            };
    }

    /// <summary>
    /// Keeps a connection from waiting forever. While it waits, a local source is checked again
    /// under its usual manual budget (a dropped check — another refresh running, a recent manual
    /// check — runs later); a source that sends requests is left to its own schedule. At the
    /// deadline the reason replaces the pending state.
    /// </summary>
    void CheckClaudeConnect()
    {
        if (claudeConnectStarted is not { } started)
            return;
        var now = time.GetLocalNow();
        if (settings.ClaudeSource == ClaudeSource.Off)
        {
            claudeConnectStarted = null;
            return;
        }
        switch (ClaudeConnection.Progress(usage[WidgetIds.Claude], started, now))
        {
            case ClaudeConnectProgress.Settled:
                claudeConnectStarted = null;
                return;
            case ClaudeConnectProgress.TimedOut:
                claudeConnectStarted = null;
                usage[WidgetIds.Claude] = ClaudeConnection.NoReading(settings.ClaudeSource);
                ReadingsChanged?.Invoke();
                return;
        }
        if (now - lastConnectCheck < TimeSpan.FromSeconds(5))
            return;
        lastConnectCheck = now;
        bool local = ClaudeConnection.ReadsLocally(
            settings.ClaudeSource,
            settings.ClaudeDesktopDirect
        );
        work.RunBackground("usage-connect", _ => RefreshAsync(local, WidgetIds.Claude));
    }

    public void Poll()
    {
        CheckClaudeConnect();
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

    bool disposed;

    /// <summary>
    /// Shutdown: stops the cache watcher and releases the direct provider's HTTP client. The
    /// refresh gate is not disposed, because a refresh that is finishing still releases it.
    /// </summary>
    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        StopWatching();
        claudeDirect.Dispose();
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
            // Review only: a manual check takes a visible moment, so "Comprobando…" and then
            // "Recién comprobado" can be observed. No provider is asked and nothing changes.
            if (force && LaunchOptions.Current.Has("--review-usage-slow"))
                await Task.Delay(TimeSpan.FromSeconds(1.5), time);
            return;
        }
        if (disposed || work.Closing || !await usageGate.WaitAsync(0))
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
                        // Only the provider call (file, JSON, DPAPI and HTTP work) leaves the UI
                        // thread; this method resumes on it and applies the result as before.
                        var lifetime = work.Lifetime;
                        IUsageProvider reader = source switch
                        {
                            ClaudeSource.Desktop when direct => claudeDirect,
                            ClaudeSource.Desktop => new ClaudeDesktopProvider(clock: time),
                            _ => new ClaudeFileProvider(directoryPath, time),
                        };
                        var claude = await Task.Run(() => reader.RefreshAsync(lifetime));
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
                var beforeLoading = usage[WidgetIds.Chatgpt];
                try
                {
                    usage[WidgetIds.Chatgpt] = usage[WidgetIds.Chatgpt] with
                    {
                        State = ConnectionState.Loading,
                        Message = "",
                        Notice = UsageNotice.CodexLoading,
                    };
                    CodexLoading?.Invoke();
                    var lifetime = work.Lifetime;
                    var codex = new CodexUsageProvider(executable, time);
                    // PATH scan and process start run off the UI thread; the result is applied
                    // here, back on it.
                    var result = await Task.Run(() => codex.RefreshAsync(lifetime));
                    if (settings.CodexEnabled && settings.CodexExecutable == executable)
                    {
                        usage[WidgetIds.Chatgpt] = result;
                        changed = true;
                    }
                    else if (usage[WidgetIds.Chatgpt].State == ConnectionState.Loading)
                    {
                        // The executable changed (or Codex was disconnected) mid-flight: the
                        // result belongs to the old one. Show what was there before the query.
                        usage[WidgetIds.Chatgpt] = beforeLoading;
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
                        UsageText.AlertTitle(snapshot.ProviderId),
                        UsageText.AlertBody(window, now)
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
