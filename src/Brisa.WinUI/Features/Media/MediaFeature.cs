using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Media.Control;

namespace Brisa.WinUI;

internal sealed class MediaFeature : IDockWidget
{
    GlobalSystemMediaTransportControlsSessionManager? mediaManager;
    GlobalSystemMediaTransportControlsSession? mediaSession;
    GlobalSystemMediaTransportControlsSession? preferredMediaSession;
    IReadOnlyList<GlobalSystemMediaTransportControlsSession> mediaSessions = [];
    string mediaSessionListKey = "";
    string mediaTitle = "Sin reproducci\u00f3n",
        mediaArtist = "Abre m\u00fasica o v\u00eddeo",
        mediaIdentity = "";
    bool mediaPlaying,
        mediaReading,
        mediaCanToggle,
        mediaCanPrevious,
        mediaCanNext;
    BitmapImage? mediaArt;
    DateTimeOffset lastMediaPoll;

    // Session events refresh the current session; the poll is a long-interval backup that also
    // finds new sessions, because Windows did not deliver session-list changes in the probe.
    static readonly TimeSpan BackupPollInterval = TimeSpan.FromSeconds(10);
    readonly Microsoft.UI.Dispatching.DispatcherQueue dispatcher;
    GlobalSystemMediaTransportControlsSession? watchedSession;
    bool refreshAgain;

    readonly IDockPanels panels;
    readonly IDockWork work;
    readonly IDockTiles tiles;
    readonly TimeProvider time;
    Action? tileUpdate;
    public string Id => WidgetIds.Music;

    public void ResetPoll() => lastMediaPoll = DateTimeOffset.MinValue;

    public MediaFeature(IDockPanels panels, IDockWork work, IDockTiles tiles, TimeProvider time)
    {
        this.panels = panels;
        this.work = work;
        this.tiles = tiles;
        this.time = time;
        dispatcher = Microsoft.UI.Dispatching.DispatcherQueue.GetForCurrentThread();
    }

    bool Watching => work.IsWidgetActive(Id) || panels.IsPageVisible(PageIds.Music);

    public void Poll()
    {
        if (Watching)
            work.RunBackground("media", _ => RefreshMediaAsync());
    }

    public void Tick(DateTimeOffset now) => tileUpdate?.Invoke();

    public void Dispose()
    {
        tileUpdate = null;
        Unwatch();
    }

    void Watch(GlobalSystemMediaTransportControlsSession? session)
    {
        if (ReferenceEquals(watchedSession, session))
            return;
        Unwatch();
        if (session == null)
            return;
        try
        {
            session.MediaPropertiesChanged += OnMediaPropertiesChanged;
            session.PlaybackInfoChanged += OnPlaybackInfoChanged;
            watchedSession = session;
        }
        catch (Exception error) when (IsSessionFailure(error))
        {
            BackgroundDiagnostics.Record("media-events", error);
        }
    }

    void Unwatch()
    {
        var session = watchedSession;
        watchedSession = null;
        if (session == null)
            return;
        try
        {
            session.MediaPropertiesChanged -= OnMediaPropertiesChanged;
            session.PlaybackInfoChanged -= OnPlaybackInfoChanged;
        }
        catch (Exception error) when (IsSessionFailure(error))
        {
            BackgroundDiagnostics.Record("media-events", error);
        }
    }

    void OnMediaPropertiesChanged(
        GlobalSystemMediaTransportControlsSession sender,
        MediaPropertiesChangedEventArgs args
    ) => QueueEventRefresh(sender);

    void OnPlaybackInfoChanged(
        GlobalSystemMediaTransportControlsSession sender,
        PlaybackInfoChangedEventArgs args
    ) => QueueEventRefresh(sender);

    // Raised on a Windows thread: hand the refresh to the UI dispatcher.
    void QueueEventRefresh(GlobalSystemMediaTransportControlsSession sender) =>
        dispatcher.TryEnqueue(() =>
        {
            if (work.Closing || !ReferenceEquals(sender, watchedSession))
                return;
            if (!Watching)
            {
                Unwatch();
                return;
            }
            work.RunBackground("media-event", _ => RefreshMediaAsync(true));
        });

    static string DurationText(TimeSpan t) =>
        t.TotalHours >= 1
            ? $"{(int)t.TotalHours:00}:{t.Minutes:00}:{t.Seconds:00}"
            : $"{(int)t.TotalMinutes:00}:{t.Seconds:00}";

    async Task RefreshMediaAsync(bool force = false)
    {
        if (work.Closing)
            return;
        if (mediaReading)
        {
            // A session event during a read is applied by one follow-up read.
            if (force)
                refreshAgain = true;
            return;
        }
        if (!force && (!Watching || time.GetLocalNow() - lastMediaPoll < BackupPollInterval))
            return;
        var before = (
            mediaTitle,
            mediaArtist,
            mediaPlaying,
            mediaArt,
            available: mediaSession != null,
            mediaCanToggle,
            mediaCanPrevious,
            mediaCanNext,
            mediaSessionListKey
        );
        mediaReading = true;
        lastMediaPoll = time.GetLocalNow();
        using var refreshTimeout = CancellationTokenSource.CreateLinkedTokenSource(work.Lifetime);
        refreshTimeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            mediaManager ??= await GlobalSystemMediaTransportControlsSessionManager
                .RequestAsync()
                .AsTask(refreshTimeout.Token)
                .WaitAsync(TimeSpan.FromSeconds(6), refreshTimeout.Token);
            if (work.Closing)
                return;
            mediaSessions = mediaManager.GetSessions().ToArray();
            mediaSessionListKey = string.Join(
                "|",
                mediaSessions.Select(s => s.SourceAppUserModelId)
            );
            var session = mediaSessions.FirstOrDefault(s => s.Equals(preferredMediaSession))
                ?? mediaManager.GetCurrentSession();
            if (
                preferredMediaSession != null
                && !mediaSessions.Any(s => s.Equals(preferredMediaSession))
            )
                preferredMediaSession = null;
            if (session == null)
            {
                mediaSession = null;
                mediaTitle = "Sin reproducci\u00f3n";
                mediaArtist = "Abre m\u00fasica o v\u00eddeo";
                mediaPlaying = mediaCanToggle = mediaCanPrevious = mediaCanNext = false;
                mediaArt = null;
                mediaIdentity = "";
            }
            else
            {
                var properties = await session
                    .TryGetMediaPropertiesAsync()
                    .AsTask(refreshTimeout.Token)
                    .WaitAsync(TimeSpan.FromSeconds(6), refreshTimeout.Token);
                if (work.Closing)
                    return;
                var playback = session.GetPlaybackInfo();
                string identity =
                    session.SourceAppUserModelId
                    + "\n"
                    + properties.Title
                    + "\n"
                    + properties.Artist
                    + "\n"
                    + properties.AlbumTitle;
                mediaSession = session;
                mediaTitle = string.IsNullOrWhiteSpace(properties.Title)
                    ? "Reproducci\u00f3n activa"
                    : properties.Title;
                mediaArtist = properties.Artist;
                mediaCanToggle = playback.Controls.IsPlayPauseToggleEnabled;
                mediaCanPrevious = playback.Controls.IsPreviousEnabled;
                mediaCanNext = playback.Controls.IsNextEnabled;
                mediaPlaying =
                    playback.PlaybackStatus
                    == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                if (identity != mediaIdentity)
                {
                    mediaIdentity = identity;
                    mediaArt = null;
                    if (properties.Thumbnail != null)
                    {
                        try
                        {
                            using var stream = await properties
                                .Thumbnail.OpenReadAsync()
                                .AsTask(refreshTimeout.Token)
                                .WaitAsync(TimeSpan.FromSeconds(6), refreshTimeout.Token);
                            var bitmap = new BitmapImage { DecodePixelWidth = 224 };
                            await bitmap
                                .SetSourceAsync(stream)
                                .AsTask(refreshTimeout.Token)
                                .WaitAsync(TimeSpan.FromSeconds(6), refreshTimeout.Token);
                            mediaArt = bitmap;
                        }
                        catch (Exception error)
                            when (IsSessionFailure(error)
                                || error is IOException or ArgumentException
                            )
                        {
                            BackgroundDiagnostics.Record("media-artwork", error);
                        }
                    }
                }
            }
        }
        catch (Exception error) when (IsSessionFailure(error))
        {
            BackgroundDiagnostics.Record("media-session", error);
            mediaSession = null;
            mediaTitle = "Multimedia no disponible";
            mediaArtist = "Windows no ha facilitado la sesi\u00f3n";
            mediaArt = null;
            mediaPlaying = false;
        }
        finally
        {
            mediaReading = false;
        }
        Watch(!work.Closing && Watching ? mediaSession : null);
        if (!work.Lifetime.IsCancellationRequested)
        {
            if (work.IsWidgetActive(Id))
                tileUpdate?.Invoke();
        }
        if (
            !work.Lifetime.IsCancellationRequested
            && panels.IsPageVisible(PageIds.Music)
            && before
                != (
                    mediaTitle,
                    mediaArtist,
                    mediaPlaying,
                    mediaArt,
                    mediaSession != null,
                    mediaCanToggle,
                    mediaCanPrevious,
                    mediaCanNext,
                    mediaSessionListKey
                )
        )
            panels.RefreshLivePage(PageIds.Music);
        if (refreshAgain && !work.Closing)
        {
            refreshAgain = false;
            await RefreshMediaAsync(true);
        }
    }

    public void Deactivate() => Dispose();

    static bool IsSessionFailure(Exception error) =>
        error
            is InvalidOperationException
                or System.Runtime.InteropServices.COMException
                or OperationCanceledException
                or TimeoutException;

    public FrameworkElement BuildTile(Action openPanel)
    {
        var art = new Grid { Width = 34, Height = 34 };
        // Artwork and placeholder stay mounted; updates only swap the source and visibility.
        var artImage = new Image
        {
            Width = 34,
            Height = 34,
            Stretch = Stretch.UniformToFill,
        };
        var artPlaceholder = Ui.Glyph("\uE8D6", 26, Ui.Palette.MediaTilePlaceholder);
        art.Children.Add(artImage);
        art.Children.Add(artPlaceholder);
        var title = Ui.Text(mediaTitle, 12, bold: true);
        title.MaxLines = 1;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var artist = Ui.Text(mediaArtist, 10, Ui.MutedColor);
        artist.MaxLines = 1;
        artist.TextTrimming = TextTrimming.CharacterEllipsis;
        var text = Ui.Stack(2);
        text.Width = 100;
        text.Children.Add(title);
        text.Children.Add(artist);
        var content = Ui.Stack(8, true);
        content.Children.Add(art);
        content.Children.Add(text);
        var tile = tiles.Tile(content, "Reproducci\u00f3n actual", openPanel, 158);
        var pauseGlyph = Ui.Glyph("\uE768", 14);
        var pause = Ui.ButtonAsync(pauseGlyph, "Pausar o reproducir", () => MediaCommandAsync(0));
        pause.Width = 30;
        pause.Height = 36;
        pause.Padding = new Thickness(3);
        var line = Ui.Stack(0, true);
        line.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(tile);
        line.Children.Add(pause);
        void Update()
        {
            title.Text = mediaTitle;
            artist.Text = mediaArtist;
            if (!ReferenceEquals(artImage.Source, mediaArt))
                artImage.Source = mediaArt;
            artImage.Visibility = mediaArt == null ? Visibility.Collapsed : Visibility.Visible;
            artPlaceholder.Visibility =
                mediaArt == null ? Visibility.Visible : Visibility.Collapsed;
            pauseGlyph.Glyph = mediaPlaying ? "\uE769" : "\uE768";
            pause.IsEnabled = mediaSession != null && mediaCanToggle;
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                pause,
                mediaPlaying ? "Pausar reproducci\u00f3n" : "Reproducir"
            );
            ToolTipService.SetToolTip(
                tile,
                mediaTitle
                    + (string.IsNullOrWhiteSpace(mediaArtist) ? "" : " \u00b7 " + mediaArtist)
            );
        }
        Update();
        tileUpdate = Update;
        return new Border
        {
            Child = line,
            Background = Ui.Brush(Ui.TileSurface),
            CornerRadius = new(14),
        };
    }

    async Task MediaCommandAsync(int command)
    {
        var session = mediaSession;
        if (session == null)
            return;
        try
        {
            bool accepted = command switch
            {
                -1 => await session.TrySkipPreviousAsync(),
                1 => await session.TrySkipNextAsync(),
                _ => await session.TryTogglePlayPauseAsync(),
            };
            if (!accepted)
            {
                panels.ShowMessage(
                    "Multimedia",
                    "La aplicaci\u00f3n no ha aceptado el control. Puedes seguir usando sus propios controles."
                );
                return;
            }
            await RefreshMediaAsync(true);
        }
        catch (Exception error)
            when (error is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            panels.ShowMessage(
                "Multimedia",
                "La sesi\u00f3n ha cambiado o ya no est\u00e1 disponible."
            );
        }
    }

    public void OpenPanel() => work.RunBackground("media-panel", async _ => await OpenPanelAsync());

    public async ValueTask OpenPanelAsync()
    {
        RenderMusic();
        await RefreshMediaAsync(true);
    }

    void RenderMusic()
    {
        var body = Ui.Stack(14);
        GlobalSystemMediaTransportControlsSession? renderedSession = null;
        GlobalSystemMediaTransportControlsSession[] choices = [];
        bool updatingSources = false;
        var sources = new ComboBox
        {
            Header = "Aplicación multimedia",
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        sources.SelectionChanged += async (_, _) =>
        {
            if (
                updatingSources
                || sources.SelectedIndex < 0
                || sources.SelectedIndex >= choices.Length
            )
                return;
            preferredMediaSession = choices[sources.SelectedIndex];
            await RefreshMediaAsync(true);
        };
        body.Children.Add(sources);
        var art = new Grid
        {
            Width = 112,
            Height = 112,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        var image = new Image
        {
            Width = 112,
            Height = 112,
            Stretch = Stretch.UniformToFill,
        };
        var placeholder = Ui.Glyph("\uE8D6", 54, Ui.Palette.MediaPanelPlaceholder);
        art.Children.Add(image);
        art.Children.Add(placeholder);
        body.Children.Add(art);
        var title = Ui.Text(mediaTitle, 24, bold: true);
        var artist = Ui.Text(mediaArtist, 13, Ui.MutedColor);
        body.Children.Add(title);
        body.Children.Add(artist);
        var transport = Ui.Stack(14);
        body.Children.Add(transport);
        var noSession = Ui.Text(
            "Abre una aplicaci\u00f3n que publique su sesi\u00f3n multimedia en Windows.",
            12,
            Ui.MutedColor
        );
        body.Children.Add(noSession);
        var seekDelay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        bool released = false;
        Action BuildTransport()
        {
            var timeline = Ui.Text("", 12, Ui.MutedColor);
            transport.Children.Add(timeline);
            var seek = new Slider
            {
                Minimum = 0,
                Maximum = 1,
                Value = 0,
                StepFrequency = 1,
                Header = "Posición de reproducción",
            };
            transport.Children.Add(seek);
            var seeking = new ControlInteraction(seek);
            bool updatingSeek = false;
            seekDelay.Tick += async (_, _) =>
            {
                seekDelay.Stop();
                var timelineSession = renderedSession;
                if (
                    work.Closing
                    || released
                    || timelineSession == null
                    || !timelineSession.Equals(mediaSession)
                    || !panels.IsPageVisible(PageIds.Music)
                )
                    return;
                if (seeking.Active)
                {
                    seekDelay.Start();
                    return;
                }
                try
                {
                    var data = timelineSession.GetTimelineProperties();
                    bool accepted = await timelineSession.TryChangePlaybackPositionAsync(
                        data.StartTime.Ticks + TimeSpan.FromSeconds(seek.Value).Ticks
                    );
                    if (!accepted && !released && Equals(timelineSession, mediaSession))
                        timeline.Text = "La aplicación no aceptó el cambio de posición.";
                }
                catch (Exception error) when (IsSessionFailure(error))
                {
                    BackgroundDiagnostics.Record("media-seek", error);
                    if (!released && Equals(timelineSession, mediaSession))
                        timeline.Text = "La sesión ya no está disponible.";
                }
            };
            seek.ValueChanged += (_, _) =>
            {
                if (!updatingSeek)
                {
                    seekDelay.Stop();
                    seekDelay.Start();
                }
            };
            void UpdateTimeline()
            {
                if (renderedSession is not { } timelineSession)
                    return;
                try
                {
                    var data = timelineSession.GetTimelineProperties();
                    var playback = timelineSession.GetPlaybackInfo();
                    double length = (data.EndTime - data.StartTime).TotalSeconds;
                    if (length <= 0 || length > TimeSpan.FromDays(7).TotalSeconds)
                    {
                        seek.IsEnabled = false;
                        timeline.Text = "Sin duración disponible";
                        return;
                    }
                    double position = (data.Position - data.StartTime).TotalSeconds;
                    if (mediaPlaying && data.LastUpdatedTime.Year > 1970)
                        position +=
                            Math.Max(0, (time.GetLocalNow() - data.LastUpdatedTime).TotalSeconds)
                            * (playback.PlaybackRate ?? 1);
                    position = Math.Clamp(position, 0, length);
                    timeline.Text =
                        DurationText(TimeSpan.FromSeconds(position))
                        + " / "
                        + DurationText(TimeSpan.FromSeconds(length));
                    seek.IsEnabled = playback.Controls.IsPlaybackPositionEnabled;
                    if (!seekDelay.IsEnabled && !seeking.Active)
                    {
                        updatingSeek = true;
                        seek.Maximum = length;
                        seek.Value = position;
                        updatingSeek = false;
                    }
                }
                catch (Exception error) when (IsSessionFailure(error))
                {
                    BackgroundDiagnostics.Record("media-timeline", error);
                    seek.IsEnabled = false;
                    timeline.Text = "La sesión ha terminado.";
                }
            }
            var buttons = Ui.Stack(8, true);
            var previous = Ui.ButtonAsync(Ui.Glyph("\uE892", 18), "Pista anterior", () =>
                MediaCommandAsync(-1)
            );
            previous.IsEnabled = mediaCanPrevious;
            buttons.Children.Add(previous);
            var toggle = Ui.ButtonAsync(
                mediaPlaying ? "Pausar" : "Reproducir",
                "Pausar o reproducir",
                () => MediaCommandAsync(0),
                true
            );
            toggle.IsEnabled = mediaCanToggle;
            buttons.Children.Add(toggle);
            var next = Ui.ButtonAsync(Ui.Glyph("\uE893", 18), "Pista siguiente", () =>
                MediaCommandAsync(1)
            );
            next.IsEnabled = mediaCanNext;
            buttons.Children.Add(next);
            transport.Children.Add(buttons);
            return () =>
            {
                previous.IsEnabled = mediaCanPrevious;
                toggle.IsEnabled = mediaCanToggle;
                next.IsEnabled = mediaCanNext;
                if (toggle.Content is TextBlock label)
                {
                    string action = mediaPlaying ? "Pausar" : "Reproducir";
                    if (label.Text != action)
                        label.Text = action;
                }
                UpdateTimeline();
            };
        }
        var updateTransport = BuildTransport();
        body.Children.Add(Ui.Button("Actualizar", "Actualizar reproducci\u00f3n", () =>
            {
                _ = RefreshMediaAsync(true);
            }));
        panels.ShowLivePage(
            new(PageIds.Music, "Lo que suena", "MULTIMEDIA DE WINDOWS", body, Update, Release: () =>
            {
                released = true;
                seekDelay.Stop();
                if (!work.IsWidgetActive(Id))
                    Unwatch();
            })
        );

        void Update()
        {
            bool sessionChanged = !Equals(renderedSession, mediaSession);
            bool sourcesChanged = !choices.SequenceEqual(mediaSessions);
            if (sessionChanged || sourcesChanged)
            {
                if (sessionChanged)
                    seekDelay.Stop();
                renderedSession = mediaSession;
                updatingSources = true;
                try
                {
                    if (sourcesChanged)
                    {
                        choices = mediaSessions.ToArray();
                        sources.ItemsSource = choices
                            .Select(s => s.SourceAppUserModelId.Split('!')[0].Split('_')[0])
                            .ToArray();
                    }
                    sources.SelectedIndex = Math.Max(
                        0,
                        Array.FindIndex(choices, s => s.Equals(renderedSession))
                    );
                }
                finally
                {
                    updatingSources = false;
                }
            }
            sources.Visibility = choices.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
            transport.Visibility =
                renderedSession == null ? Visibility.Collapsed : Visibility.Visible;
            noSession.Visibility =
                renderedSession == null ? Visibility.Visible : Visibility.Collapsed;
            if (title.Text != mediaTitle)
                title.Text = mediaTitle;
            if (artist.Text != mediaArtist)
                artist.Text = mediaArtist;
            if (!ReferenceEquals(image.Source, mediaArt))
                image.Source = mediaArt;
            image.Visibility = mediaArt == null ? Visibility.Collapsed : Visibility.Visible;
            placeholder.Visibility = mediaArt == null ? Visibility.Visible : Visibility.Collapsed;
            if (renderedSession != null)
                updateTransport();
        }
    }
}
