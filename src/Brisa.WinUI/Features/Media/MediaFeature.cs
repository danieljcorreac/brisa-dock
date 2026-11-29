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
    bool mediaFailed;
    string? mediaNotice;
    Microsoft.UI.Dispatching.DispatcherQueueTimer? noticeTimer;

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
        // Schedule nothing when the backup interval has not elapsed or a read is running.
        if (Watching && !mediaReading && time.GetLocalNow() - lastMediaPoll >= BackupPollInterval)
            work.RunBackground("media", _ => RefreshMediaAsync());
    }

    // The tile is written from the refresh path when a session or its playback changes; the
    // scheduled tick is only a slow safety net and writes nothing when the values are unchanged.
    public TimeSpan TickInterval => TimeSpan.FromSeconds(30);

    public void Tick(DateTimeOffset now) => tileUpdate?.Invoke();

    public void Dispose()
    {
        tileUpdate = null;
        noticeTimer?.Stop();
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
            mediaFailed = false;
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
                // Without an artist, name the app that plays it.
                mediaArtist = string.IsNullOrWhiteSpace(properties.Artist)
                    ? MediaText.SourceLabel(session.SourceAppUserModelId)
                    : properties.Artist;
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
            mediaFailed = true;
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

    static void SetText(TextBlock text, string value)
    {
        if (text.Text != value)
            text.Text = value;
    }

    static void SetName(Control control, string name)
    {
        if (Microsoft.UI.Xaml.Automation.AutomationProperties.GetName(control) == name)
            return;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(control, name);
        ToolTipService.SetToolTip(control, name);
    }

    /// <summary>The artist line: the artist, else the source app's name, else empty.</summary>
    string ArtistLine => mediaNotice ?? mediaArtist;

    public FrameworkElement BuildTile(Action openPanel)
    {
        var art = new Grid { Width = ArtSize, Height = ArtSize };
        // Artwork and placeholder stay mounted; updates only swap the source and visibility.
        var artImage = new Image
        {
            Width = ArtSize,
            Height = ArtSize,
            Stretch = Stretch.UniformToFill,
        };
        var artPlaceholder = Ui.Glyph("", 24, Ui.Palette.MediaTilePlaceholder);
        art.Children.Add(artImage);
        art.Children.Add(artPlaceholder);
        var title = Ui.Text("", 12, bold: true);
        title.MaxLines = 1;
        title.TextWrapping = TextWrapping.NoWrap;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        var artist = Ui.Text("", 10, Ui.MutedColor);
        artist.MaxLines = 1;
        artist.TextWrapping = TextWrapping.NoWrap;
        artist.TextTrimming = TextTrimming.CharacterEllipsis;
        var text = Ui.Stack(2);
        text.Width = TileTextWidth;
        text.Children.Add(title);
        text.Children.Add(artist);
        var content = Ui.Stack(ArtGap, true);
        content.Children.Add(art);
        content.Children.Add(text);
        var tile = tiles.Tile(content, "Reproducción actual", openPanel, TileWidth);
        // One surface for the tile and its pause button: neither draws its own background.
        tile.Background = Ui.Brush(DockColors.Transparent);
        // The content starts one inset from the left edge, as the button ends one inset from
        // the right edge; the tile's right padding is the gap before the button.
        tile.Padding = new Thickness(Inset, 6, ButtonGap, 6);
        tile.HorizontalContentAlignment = HorizontalAlignment.Left;
        var pauseGlyph = Ui.Glyph("", 14);
        var pause = new Button
        {
            Content = pauseGlyph,
            Width = PauseWidth,
            Height = 36,
            Padding = new Thickness(0),
            Margin = new Thickness(0, 0, Inset, 0),
            CornerRadius = new CornerRadius(PauseWidth / 2),
            Background = Ui.Brush(DockColors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        // Disabled (no session), the button is only its dimmed glyph, without the template's disc.
        pause.Resources["ButtonBackgroundDisabled"] = Ui.Brush(DockColors.Transparent);
        pause.Resources["ButtonBorderBrushDisabled"] = Ui.Brush(DockColors.Transparent);
        pause.Click += async (_, _) =>
            await ((App)Application.Current).RunUiActionAsync(() => MediaCommandAsync(0));
        var line = Ui.Stack(0, true);
        line.VerticalAlignment = VerticalAlignment.Center;
        line.Children.Add(tile);
        line.Children.Add(pause);
        string? shownIdentity = null;
        string? shownTitle = null;
        void Update()
        {
            bool trackChanged = shownIdentity != null && shownIdentity != mediaIdentity;
            shownIdentity = mediaIdentity;
            SetText(title, mediaTitle);
            SetText(artist, ArtistLine);
            if (!ReferenceEquals(artImage.Source, mediaArt))
                artImage.Source = mediaArt;
            artImage.Visibility = mediaArt == null ? Visibility.Collapsed : Visibility.Visible;
            artPlaceholder.Visibility =
                mediaArt == null ? Visibility.Visible : Visibility.Collapsed;
            // With no session the artwork slot gives its width to the message, so it reads whole.
            bool idle = mediaSession == null;
            art.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
            double textWidth = idle ? IdleTextWidth : TileTextWidth;
            if (text.Width != textWidth)
                text.Width = textWidth;
            if (trackChanged)
            {
                Ui.Crossfade(text, 140);
                Ui.Crossfade(art, 140);
            }
            string glyph = mediaPlaying ? "" : "";
            if (pauseGlyph.Glyph != glyph)
                pauseGlyph.Glyph = glyph;
            bool canToggle = mediaSession != null && mediaCanToggle;
            if (pause.IsEnabled != canToggle)
            {
                pause.IsEnabled = canToggle;
                pause.Opacity = canToggle ? 1 : .45;
            }
            // Name and tooltip change together.
            SetName(pause, mediaPlaying ? "Pausar reproducción" : "Reproducir");
            if (shownTitle != mediaTitle + "\n" + ArtistLine)
            {
                shownTitle = mediaTitle + "\n" + ArtistLine;
                string reading =
                    mediaTitle + (string.IsNullOrWhiteSpace(ArtistLine) ? "" : " · " + ArtistLine);
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(
                    tile,
                    mediaSession == null
                        ? "Reproducción actual"
                        : "Reproducción actual: " + mediaTitle
                );
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(tile, reading);
                ToolTipService.SetToolTip(tile, reading);
            }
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

    // The descriptor width covers the tile and its pause button together:
    // inset | artwork, gap, text | gap | button | inset.
    const double Inset = 8;
    const double ArtGap = 8;
    const double ButtonGap = 4;
    const double ArtSize = 32;
    const double PauseWidth = 30;
    static readonly double TileWidth = MediaWidgets.Music.Width - PauseWidth - Inset;
    static readonly double TileTextWidth = TileWidth - Inset - ButtonGap - ArtSize - ArtGap;

    // Without a session there is no artwork, so the text uses the whole tile.
    static readonly double IdleTextWidth = TileWidth - Inset - ButtonGap;

    /// <summary>
    /// Shows a short message in the tile's artist line and the panel's status line, then clears
    /// it; a failed command no longer opens a page over the dock.
    /// </summary>
    void Notify(string message)
    {
        mediaNotice = message;
        noticeTimer ??= CreateNoticeTimer();
        noticeTimer.Stop();
        noticeTimer.Start();
        RefreshViews();
    }

    Microsoft.UI.Dispatching.DispatcherQueueTimer CreateNoticeTimer()
    {
        var timer = dispatcher.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(4);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            mediaNotice = null;
            if (!work.Closing)
                RefreshViews();
        };
        return timer;
    }

    void RefreshViews()
    {
        if (work.IsWidgetActive(Id))
            tileUpdate?.Invoke();
        panels.RefreshLivePage(PageIds.Music);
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
                Notify("La aplicación no aceptó el control");
                return;
            }
            await RefreshMediaAsync(true);
        }
        catch (Exception error)
            when (error is InvalidOperationException or System.Runtime.InteropServices.COMException)
        {
            Notify("La sesión ya no está disponible");
        }
    }

    public void OpenPanel() => work.RunBackground("media-panel", async _ => await OpenPanelAsync());

    public async ValueTask OpenPanelAsync()
    {
        RenderMusic();
        await RefreshMediaAsync(true);
    }

    /// <summary>Formats the seek thumb's tooltip, in seconds, as a playback position.</summary>
    sealed class PositionText : Microsoft.UI.Xaml.Data.IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, string language) =>
            MediaText.Duration(value is double seconds ? seconds : 0);

        public object ConvertBack(
            object value,
            Type targetType,
            object parameter,
            string language
        ) => throw new NotSupportedException();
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
        var placeholder = Ui.Glyph("", 54, Ui.Palette.MediaPanelPlaceholder);
        art.Children.Add(image);
        art.Children.Add(placeholder);
        body.Children.Add(art);
        var heading = Ui.Stack(4);
        // A long title wraps to two lines at most, so it never grows the panel; the full text
        // is in the tooltip.
        var title = Ui.Text("", 22, bold: true);
        title.MaxLines = 2;
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        title.TextAlignment = TextAlignment.Center;
        var artist = Ui.Text("", 13, Ui.MutedColor);
        artist.MaxLines = 1;
        artist.TextTrimming = TextTrimming.CharacterEllipsis;
        artist.TextAlignment = TextAlignment.Center;
        heading.Children.Add(title);
        heading.Children.Add(artist);
        body.Children.Add(heading);
        var status = Ui.Status(12);
        status.TextAlignment = TextAlignment.Center;
        body.Children.Add(status);
        var transport = Ui.Stack(14);
        body.Children.Add(transport);
        var noSession = Ui.Text("", 12, Ui.MutedColor);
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
                ThumbToolTipValueConverter = new PositionText(),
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
                        status.Text = "La aplicación no aceptó el cambio de posición.";
                }
                catch (Exception error) when (IsSessionFailure(error))
                {
                    BackgroundDiagnostics.Record("media-seek", error);
                    if (!released && Equals(timelineSession, mediaSession))
                        status.Text = "La sesión ya no está disponible.";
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
                        if (seek.IsEnabled)
                            seek.IsEnabled = false;
                        SetText(timeline, "Sin duración disponible");
                        return;
                    }
                    double position = (data.Position - data.StartTime).TotalSeconds;
                    if (mediaPlaying && data.LastUpdatedTime.Year > 1970)
                        position +=
                            Math.Max(0, (time.GetLocalNow() - data.LastUpdatedTime).TotalSeconds)
                            * (playback.PlaybackRate ?? 1);
                    position = Math.Clamp(position, 0, length);
                    // Paused playback does not move: these writes are skipped when unchanged.
                    SetText(
                        timeline,
                        MediaText.Duration(position) + " / " + MediaText.Duration(length)
                    );
                    bool canSeek = playback.Controls.IsPlaybackPositionEnabled;
                    if (seek.IsEnabled != canSeek)
                        seek.IsEnabled = canSeek;
                    if (!seekDelay.IsEnabled && !seeking.Active)
                    {
                        updatingSeek = true;
                        if (seek.Maximum != length)
                            seek.Maximum = length;
                        if (Math.Abs(seek.Value - position) >= .5)
                            seek.Value = position;
                        updatingSeek = false;
                    }
                }
                catch (Exception error) when (IsSessionFailure(error))
                {
                    BackgroundDiagnostics.Record("media-timeline", error);
                    if (seek.IsEnabled)
                        seek.IsEnabled = false;
                    SetText(timeline, "La sesión ha terminado.");
                }
            }
            var buttons = Ui.Stack(10, true);
            buttons.HorizontalAlignment = HorizontalAlignment.Center;
            Button Transport(string glyph, string name, int command, bool accent = false)
            {
                var button = Ui.ButtonAsync(
                    Ui.Glyph(glyph, 18, accent ? Ui.Palette.HighlightText : null),
                    name,
                    () => MediaCommandAsync(command),
                    accent
                );
                button.Width = accent ? 64 : 52;
                button.HorizontalAlignment = HorizontalAlignment.Center;
                return button;
            }
            var previous = Transport("", "Pista anterior", -1);
            var toggle = Transport(
                mediaPlaying ? "" : "",
                mediaPlaying ? "Pausar" : "Reproducir",
                0,
                accent: true
            );
            var next = Transport("", "Pista siguiente", 1);
            buttons.Children.Add(previous);
            buttons.Children.Add(toggle);
            buttons.Children.Add(next);
            transport.Children.Add(buttons);
            return () =>
            {
                if (previous.IsEnabled != mediaCanPrevious)
                    previous.IsEnabled = mediaCanPrevious;
                if (toggle.IsEnabled != mediaCanToggle)
                    toggle.IsEnabled = mediaCanToggle;
                if (next.IsEnabled != mediaCanNext)
                    next.IsEnabled = mediaCanNext;
                if (toggle.Content is FontIcon icon)
                {
                    string glyph = mediaPlaying ? "" : "";
                    if (icon.Glyph != glyph)
                        icon.Glyph = glyph;
                }
                SetName(toggle, mediaPlaying ? "Pausar" : "Reproducir");
                UpdateTimeline();
            };
        }
        var updateTransport = BuildTransport();
        body.Children.Add(Ui.Button("Actualizar", "Actualizar reproducción", () =>
            {
                _ = RefreshMediaAsync(true);
            }));
        string? shownIdentity = null;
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
                            .Select(s =>
                                MediaText.SourceLabel(s.SourceAppUserModelId)
                                    is { Length: > 0 } label
                                    ? label
                                    : "Aplicación"
                            )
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
            SetText(
                noSession,
                mediaFailed
                    ? "Windows no ha facilitado la sesión multimedia. Prueba a actualizar en unos segundos."
                    : "Abre una aplicación que publique su sesión multimedia en Windows."
            );
            if (title.Text != mediaTitle)
            {
                title.Text = mediaTitle;
                ToolTipService.SetToolTip(title, mediaTitle);
            }
            SetText(artist, mediaArtist);
            SetText(status, mediaNotice ?? "");
            if (!ReferenceEquals(image.Source, mediaArt))
                image.Source = mediaArt;
            image.Visibility = mediaArt == null ? Visibility.Collapsed : Visibility.Visible;
            placeholder.Visibility = mediaArt == null ? Visibility.Visible : Visibility.Collapsed;
            if (shownIdentity != null && shownIdentity != mediaIdentity)
            {
                Ui.Crossfade(heading, 150);
                Ui.Crossfade(art, 150);
            }
            shownIdentity = mediaIdentity;
            if (renderedSession != null)
                updateTransport();
        }
    }
}
