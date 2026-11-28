using System.Diagnostics;
using System.Globalization;
using System.IO;
using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Shapes;
using Windows.ApplicationModel.DataTransfer;
using Windows.Graphics;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.System;

namespace Brisa.WinUI;

public sealed partial class MainWindow : Window
{
    // Composition point for the dock's time source; features receive it through their constructors.
    readonly TimeProvider clock = TimeProvider.System;
    readonly SettingsStore store;
    readonly SettingsSaveQueue saves;
    readonly BackgroundWork background = new(BackgroundDiagnostics.Record);
    readonly DockSettings settings;
    SystemMetricsFeature? systemMetrics;
    SystemMetricsFeature metrics => systemMetrics ??= CreateSystemMetrics();
    WeatherFeature? weather;
    MediaFeature? media;
    SoundFeature? sound;
    WeatherFeature weatherFeature => weather ??= new(this, this, this, this, this, clock);
    MediaFeature mediaFeature => media ??= new(this, this, this, clock);
    SoundFeature soundFeature => sound ??= new(this, this, this, this, clock);
    readonly TasksFeature tasksFeature;
    NotesFeature? notes;
    NotesFeature notesFeature => notes ??= new(this, this, this, this, clock);
    readonly SessionFeature sessions;
    readonly CalendarFeature calendarFeature;
    readonly UsageService usageFeature;
    LocalUtilitiesFeature? utilities;
    LocalUtilitiesFeature localUtilities => utilities ??= new(this, this, this, this, clock);
    AppLibraryFeature? library;
    AppLibraryFeature appLibrary =>
        library ??= new(
            this,
            this,
            this,
            this,
            ShowAppsManager,
            LoadIconAsync,
            () => runningApps,
            BringAppIntoView,
            AddAppAsync,
            ShowAppWindows
        );
    bool QuietNow =>
        AlertPolicy.IsQuiet(
            clock.GetLocalNow().DateTime,
            settings.QuietHours,
            settings.QuietStart,
            settings.QuietEnd
        );

    readonly StackPanel row = Ui.Stack(4, true);
    readonly WidgetRegistry widgets;
    readonly DockTickDispatch ticks;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    readonly CancellationTokenSource lifetime = new();
    readonly Border shell;
    readonly ScrollViewer dockScroll;
    readonly Viewbox dockContent;
    readonly Grid dockViewport;
    DockBehavior? dockBehavior;
    DesktopReservation? reservation;
    PanelWindow? panel;
    FrameworkElement? activeAnchor;
    bool openingPanelFromDock;
    Action? livePanelUpdate;
    Action? releaseLivePanel;

    void ReleaseLivePanel()
    {
        livePanelUpdate = null;
        var release = releaseLivePanel;
        releaseLivePanel = null;
        release?.Invoke();
    }

    bool building,
        closing,
        dockActive;
    double fitScale = 1;

    public MainWindow(string? dataDirectory = null)
    {
        updateStartup = clock.GetUtcNow();
        AppLaunchers.Clock =
            DesktopWindows.Clock =
            SteamApplications.Clock =
            InstalledApplications.Clock =
            ShellIcons.Clock =
                clock;
        widgets = new(clock: clock);
        InitializeComponent();
        ticks = new(
            periodic,
            widgets,
            DispatcherQueue,
            () => closing,
            () => dockBehavior?.TilesVisible,
            () => panel?.AppWindow.IsVisible == true,
            () => Tick(),
            clock
        );
        Title = "Brisa Dock";
        Native.SetAppIcon(this);
        store = new(
            dataDirectory ?? System.IO.Path.Combine(AppContext.BaseDirectory, "data"),
            BackgroundDiagnostics.Record,
            clock
        );
        settings = store.Load();
        saves = new(store, _ => DispatcherQueue.TryEnqueue(() =>
            {
                if (!closing)
                    ReportSaveFailure();
            }));
        // Only IResidentFeature implementations are created here: reminders, session checkpoints
        // and quota readings work without tiles. Other features are created on first use.
        tasksFeature = new(this, this, this, this, this, clock);
        sessions = new(this, this, this, this, this, clock, PersistSessionCheckpoint);
        sessions.Restore();
        calendarFeature = new(this, this, this, this, this, clock);
        usageFeature = new(this, this, this, this, this, this, store.DirectoryPath, clock);
        RegisterWidgets();
        RegisterPeriodicWork();
        ApplyPreferences();
        SetReviewQuotas();
        row.VerticalAlignment = VerticalAlignment.Center;
        SetupPinnedDrag();
        dockContent = new Viewbox
        {
            Child = row,
            Stretch = Stretch.Fill,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        dockViewport = new Grid { HorizontalAlignment = HorizontalAlignment.Left };
        dockViewport.Children.Add(dockContent);
        dockScroll = new ScrollViewer
        {
            Content = dockViewport,
            HorizontalScrollMode = ScrollMode.Enabled,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollMode = ScrollMode.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center,
        };
        dockScroll.PointerWheelChanged += (_, e) =>
        {
            if (dockScroll.ScrollableWidth > 0)
            {
                dockScroll.ChangeView(
                    Math.Clamp(
                        dockScroll.HorizontalOffset
                            - e.GetCurrentPoint(dockScroll).Properties.MouseWheelDelta / 2d,
                        0,
                        dockScroll.ScrollableWidth
                    ),
                    null,
                    null,
                    false
                );
                e.Handled = true;
            }
        };
        dockScroll.DragOver += (_, e) =>
        {
            if (!editingDock || dockScroll.ScrollableWidth <= 0)
                return;
            double x = e.GetPosition(dockScroll).X;
            double delta =
                x < 28 ? -18
                : x > dockScroll.ActualWidth - 28 ? 18
                : 0;
            if (delta != 0)
                dockScroll.ChangeView(
                    Math.Clamp(dockScroll.HorizontalOffset + delta, 0, dockScroll.ScrollableWidth),
                    null,
                    null,
                    true
                );
        };
        shell = new Border
        {
            Child = dockScroll,
            Padding = new Thickness(12),
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
        };
        Content = shell;
        SetSurface();
        Native.Style(this, settings.AlwaysOnTop);
        BuildDock();
        ConfigureKeyboard(shell);
        Activated += (_, e) =>
        {
            dockActive = e.WindowActivationState != WindowActivationState.Deactivated;
            if (e.WindowActivationState == WindowActivationState.Deactivated)
                cancelWidgetDrag?.Invoke();
            else
                DispatcherQueue.TryEnqueue(EnsureDockKeyboardFocus);
        };
        dockBehavior = new DockBehavior(
            this,
            settings,
            () => DockBounds,
            () =>
                editingDock
                || draggingPinned
                || openDockMenus > 0
                || panel?.AppWindow.IsVisible == true
                || DockHasKeyboardFocus(),
            () => panel?.AppWindow.Hide(),
            clock
        );
        dockBehavior.TilesRevealed += ticks.QueueVisibleTileRefresh;
        SetupWindowsIntegration();
        try
        {
            reservation = new(WinRT.Interop.WindowNative.GetWindowHandle(this), () =>
            {
                displayDebounce.Stop();
                displayDebounce.Start();
            });
        }
        catch (InvalidOperationException error)
        {
            BackgroundDiagnostics.Record("desktop-reservation", error);
        }
        dockScroll.IsTabStop = false;
        shell.Loaded += (_, _) =>
        {
            PositionDock();
            EnsureDockKeyboardFocus();
            OpenReviewPage();
            if (store.Warning is { } warning)
                ShowMessage("Ajustes", CoreText.SettingsWarning(warning));
            else
                ReadMaintenanceResult();
        };
        shell.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                if (editingDock)
                    SetDockEditing(false);
                else
                    panel?.AppWindow.Hide();
            }
        };
        timer.Tick += (_, _) =>
        {
            if (closing)
                return;
            Tick(immediate: false);
            ticks.RunScheduledSources();
        };
        timer.Start();
        Tick();
        Closed += (_, _) =>
        {
            closing = true;
            trayQuickMenu?.Dismiss();
            cancelWidgetDrag?.Invoke();
            StopEditorTransitions();
            sessions.SaveSessionState(flush: true);
            saves.Dispose();
            displayDebounce.Stop();
            reservation?.Dispose();
            windowsIntegration?.Dispose();
            dockBehavior?.Dispose();
            usageFeature.StopWatching();
            lifetime.Cancel();
            usageFeature.Dispose();
            timer.Stop();
            widgets.Dispose();
            panel?.Close();
        };
        AppWindow.Changed += (_, e) =>
        {
            if (e.DidSizeChange && !building)
                Native.Round(this, AppWindow.Size.Width, AppWindow.Size.Height);
        };
    }

    bool DockHasKeyboardFocus() =>
        dockActive
        && shell.XamlRoot != null
        && FocusManager.GetFocusedElement(shell.XamlRoot)
            is Control { FocusState: FocusState.Keyboard };

    void ApplyPreferences()
    {
        ApplyAccessibilityPreferences();
        Ui.Light = Ui.HighContrast ? ContrastColors.Light : settings.Theme == Theme.Light;
        Ui.Midnight = settings.Theme == Theme.Midnight;
        Ui.TintStrength = settings.TintStrength;
        Ui.HoverNames = settings.HoverNames;
        Ui.RefreshContrast();
        if (Ui.ReducedMotion)
            StopEditorTransitions();
    }

    void SetSurface()
    {
        shell.RequestedTheme = Ui.Light ? ElementTheme.Light : ElementTheme.Dark;
        shell.Background = Ui.Brush(
            Ui.Translucent ? (Ui.Light ? "#70" : "#88") + Ui.BaseColor[1..] : Ui.BaseColor
        );
        shell.BorderBrush = null;
        shell.BorderThickness = new Thickness(0);
        if (
            Ui.Translucent
            && SystemBackdrop is GlassBackdrop existing
            && existing.Matches(Ui.Light, Ui.BaseColor)
        )
            existing.UpdateTint(Ui.TintStrength);
        else
            SystemBackdrop = Ui.Translucent
                ? new GlassBackdrop(Ui.Light, Ui.TintStrength, Ui.BaseColor)
                : null;
    }

    void Save()
    {
        settings.PinnedOrder = PinnedLayout.Normalize(settings);
        QueueSettingsChange();
    }

    void QueueSettingsChange() => saves.Queue(settings);

    internal void FlushBeforeUiFailureExit() => sessions.SaveSessionState(flush: true);

    internal const string FailureProbeNote = "Unsaved fixture note";

    internal void QueueFailureProbeSettings()
    {
        settings.Note = FailureProbeNote;
        QueueSettingsChange();
    }

    void PersistSessionCheckpoint(bool flush, bool propagateFailure)
    {
        // A note being typed is part of every checkpoint (closing, backups, updates, failures).
        notes?.ApplyPendingEdit();
        try
        {
            QueueSettingsChange();
            if (flush || closing)
                saves.Flush();
        }
        catch (Exception e)
            when (!propagateFailure && e is (IOException or UnauthorizedAccessException))
        {
            if (!closing)
                ReportSaveFailure();
        }
    }

    void ReportSaveFailure() =>
        ShowMessage(
            "No se pudo guardar",
            "Los cambios siguen en esta sesión. Revisa que la carpeta de Brisa permita escribir."
        );

    void BuildDock()
    {
        if (closing)
            return;
        cancelWidgetDrag?.Invoke();
        PrepareMonitor();
        var previousPositions = CaptureWidgetPositions();
        StopEditorTransitions();
        var previousApps = CaptureAppPositions();
        building = true;
        CancelPinnedDrag();
        pinnedTargets.Clear();
        appMotionTargets.Clear();
        row.Children.Clear();
        Ui.HoverNames = settings.HoverNames;
        widgets.BeginRebuild();
        appIndicators.Clear();
        editTargets.Clear();
        row.Spacing = settings.WidgetSpacing;
        foreach (string id in settings.Widgets)
        {
            var definition = WidgetCatalog.Find(id);
            if (definition == null)
                continue;
            var tile = widgets.BuildTile(definition);
            if (editingDock)
                tile = WidgetEditor(definition, tile);
            row.Children.Add(new Border { Child = ConfigureDockTile(tile, id), Tag = id });
        }
        widgets.EndRebuild();
        AddDockControls();
        SizeDock();
        Tick();
        AnimateWidgetPositions(previousPositions, previousApps);
    }

    FrameworkElement ConfigureDockTile(FrameworkElement tile, string id)
    {
        tile.Tag = id;
        var menu = new MenuFlyout();
        void Item(string text, string glyph, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, Icon = Ui.Glyph(glyph, 16) };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
        }
        Item(editingDock ? "Terminar organización" : "Organizar en la barra", "\uE70F", () =>
            SetDockEditing(!editingDock)
        );
        Item("Organizar desde la lista…", "\uE8A4", ShowOrder);
        menu.Items.Add(new MenuFlyoutSeparator());
        Item("Mover a la izquierda", "\uE76B", () => ShiftWidget(id, -1));
        Item("Mover a la derecha", "\uE76C", () => ShiftWidget(id, 1));
        menu.Items.Add(new MenuFlyoutSeparator());
        Item("Añadir widgets…", "\uE710", ShowGallery);
        Item("Quitar este widget", "\uE74D", () => RemoveWidgetAnimated(id));
        TrackDockMenu(menu);
        tile.ContextRequested += (_, args) =>
        {
            args.Handled = true;
            menu.ShowAt(
                tile,
                new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions
                {
                    Placement =
                        settings.Edge == Edge.Top
                            ? Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom
                            : Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Top,
                }
            );
        };
        return tile;
    }

    void AddDockControls()
    {
        AddDivider();
        if (editingDock)
        {
            var state = Ui.Stack(3);
            state.VerticalAlignment = VerticalAlignment.Center;
            state.Children.Add(Ui.Text("EDITANDO", 10, Ui.Palette.EditingAccent, true));
            state.Children.Add(
                Ui.Text(
                    settings.DockLocked ? "Arrastre bloqueado" : "Arrastra para mover",
                    10,
                    Ui.MutedColor
                )
            );
            row.Children.Add(new Border { Child = state, Padding = new Thickness(8, 0, 8, 0) });
            var doneContent = Ui.Stack(6, true);
            doneContent.Children.Add(Ui.Glyph("\uE73E", 16));
            doneContent.Children.Add(Ui.Text("Listo", 12, bold: true));
            var done = Tile(
                doneContent,
                "Terminar edición del dock",
                () => SetDockEditing(false),
                84,
                DockTileKind.Content
            );
            done.Background = Ui.Brush(Ui.Surface);
            row.Children.Add(done);
        }
        else
        {
            row.Children.Add(Tile(Ui.Glyph("\uE710", 20), "Añadir widgets", ShowGallery, 42));
            var edit = Tile(
                Ui.Glyph(
                    editingDock ? "\uE73E" : "\uE70F",
                    19,
                    editingDock ? Ui.Palette.EditingAccent : Ui.MutedColor
                ),
                editingDock ? "Terminar organización" : "Organizar widgets en la barra",
                () => SetDockEditing(!editingDock),
                42
            );
            if (editingDock)
                edit.Background = Ui.Brush(Ui.Surface);
            row.Children.Add(edit);
            var preferences = Tile(
                Ui.Glyph("\uE713", 20, Ui.MutedColor),
                "Personalizar Brisa",
                ShowSettings,
                42
            );
            preferences.RightTapped += (_, args) =>
            {
                if (windowsIntegration != null)
                {
                    args.Handled = true;
                    windowsIntegration.ShowQuickMenu();
                }
            };
            row.Children.Add(preferences);
        }
    }

    void SizeDock()
    {
        row.Measure(new Windows.Foundation.Size(double.PositiveInfinity, 80));
        var a = DockWorkArea;
        double dpi = Native.Dpi(this);
        fitScale = settings.Scale;
        double contentWidth = row.DesiredSize.Width;
        // Keep hover overflow inside the scroll viewport, including at either end.
        double sideInset = Math.Max(
            settings.DockPadding,
            Math.Ceiling(70 * (settings.Magnification - 1) / 2 + 3)
        );
        double natural = (contentWidth + sideInset * 2 + 2) * fitScale;
        double width =
            settings.WidthPercent > 0
                ? (a.Width / dpi - settings.EdgeDistance * 2) * settings.WidthPercent / 100d
                : natural;
        width = Math.Clamp(width, Math.Min(240, a.Width / dpi - 16), a.Width / dpi - 16);
        row.RenderTransform = null;
        dockContent.Width = contentWidth * fitScale;
        dockContent.Height = Math.Max(Ui.DockTileHeight, row.DesiredSize.Height) * fitScale;
        double dockHeight = Math.Ceiling(
            Math.Max(90, Ui.DockTileHeight * settings.Magnification + 12)
        );
        dockViewport.Width = (contentWidth + sideInset * 2) * fitScale;
        dockViewport.Height = dockHeight * fitScale;
        dockContent.Margin = new Thickness(sideInset * fitScale, 0, sideInset * fitScale, 0);
        shell.Padding = new Thickness(0);
        row.HorizontalAlignment = HorizontalAlignment.Left;
        Native.Resize(this, (int)(width * dpi), (int)(dockHeight * fitScale * dpi));
        building = false;
        PositionDock();
    }

    void AddDivider() =>
        row.Children.Add(
            new Border
            {
                Width = 1,
                Height = 28,
                Background = Ui.Brush(Ui.Palette.WidgetDivider),
                Margin = new Thickness(6, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
            }
        );

    /// <summary>
    /// Builds a dock tile. Icon tiles (applications, groups, dock controls) magnify on hover by
    /// the user's magnification setting; content tiles (widgets) lift slightly. Both scale down
    /// briefly while pressed. All motion is skipped under reduced motion.
    /// </summary>
    Button Tile(
        UIElement content,
        string name,
        Action action,
        double width,
        DockTileKind kind = DockTileKind.Icon
    )
    {
        Button? button = null;
        button = Ui.Button(content, name, () =>
        {
            activeAnchor = button;
            bool previous = openingPanelFromDock;
            openingPanelFromDock = true;
            try
            {
                action();
            }
            finally
            {
                openingPanelFromDock = previous;
            }
        });
        button.Width = width;
        button.Height = Ui.DockTileHeight;
        button.Padding = new Thickness(6);
        button.Background = Ui.Brush(width > 50 ? Ui.TileSurface : DockColors.Transparent);
        // High contrast draws tiles in the window color: the outline keeps each content tile
        // distinct from the dock and its neighbours. The dock rebuilds when contrast changes.
        button.BorderThickness = new Thickness(Ui.HighContrast && width > 50 ? 1 : 0);
        button.CornerRadius = new(14);
        if (!Ui.HoverNames)
            ToolTipService.SetToolTip(button, null);
        var transform = new CompositeTransform();
        button.RenderTransform = transform;
        button.RenderTransformOrigin = new(.5, .5);
        bool hovered = false,
            pressed = false;
        void Move(int milliseconds)
        {
            double scale = DockTileMotion.Scale(kind, settings.Magnification, hovered, pressed);
            Ui.Animate(transform, "ScaleX", scale, milliseconds);
            Ui.Animate(transform, "ScaleY", scale, milliseconds);
            Ui.Animate(
                transform,
                "TranslateY",
                !hovered ? 0
                    : settings.Edge == Edge.Bottom ? -2
                    : 2,
                milliseconds
            );
        }
        button.PointerEntered += (_, _) =>
        {
            hovered = true;
            if (!Ui.ReducedMotion)
                Move(DockTileMotion.HoverInMs);
        };
        button.PointerExited += (_, _) =>
        {
            hovered = pressed = false;
            Move(DockTileMotion.HoverOutMs);
        };
        // Buttons handle pointer presses themselves, so listen to handled events too.
        void Press(bool down)
        {
            if (pressed == down)
                return;
            pressed = down;
            if (!Ui.ReducedMotion)
                Move(DockTileMotion.PressMs);
        }
        button.AddHandler(
            UIElement.PointerPressedEvent,
            new PointerEventHandler(
                (_, e) =>
                {
                    if (e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
                        Press(true);
                }
            ),
            true
        );
        button.AddHandler(
            UIElement.PointerReleasedEvent,
            new PointerEventHandler((_, _) => Press(false)),
            true
        );
        button.PointerCanceled += (_, _) => Press(false);
        button.PointerCaptureLost += (_, _) => Press(false);
        tileHoverResets.AddOrUpdate(button, () =>
        {
            hovered = pressed = false;
            Move(DockTileMotion.HoverOutMs);
        });
        return button;
    }

    readonly System.Runtime.CompilerServices.ConditionalWeakTable<Button, Action> tileHoverResets =
    [];

    /// <summary>
    /// Ends the hover state of a tile whose pointer was captured elsewhere (a pinned drag
    /// captures the row), which never receives the pointer exit that would end it.
    /// </summary>
    void EndTileHover(Button tile)
    {
        VisualStateManager.GoToState(tile, "Normal", false);
        if (tileHoverResets.TryGetValue(tile, out var reset))
            reset();
    }

    void BringAppIntoView(string key) =>
        DispatcherQueue.TryEnqueue(() =>
        {
            if (!closing)
                appMotionTargets
                    .FirstOrDefault(entry => entry.Key == key)
                    .Tile?.StartBringIntoView(
                        new BringIntoViewOptions { AnimationDesired = false }
                    );
        });

    readonly System.Runtime.CompilerServices.ConditionalWeakTable<
        ShellIcon,
        Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap
    > iconImages = new();

    async Task LoadIconAsync(Grid holder, string target, double? size = null)
    {
        try
        {
            var icon = await ShellIcons.Read(target);
            if (icon == null || closing)
                return;
            // One bitmap per extracted icon, shared by every tile and size that shows it; it
            // goes away with the icon when the icon cache drops it.
            if (!iconImages.TryGetValue(icon, out var image))
            {
                image = new Microsoft.UI.Xaml.Media.Imaging.WriteableBitmap(
                    icon.Width,
                    icon.Height
                );
                using (
                    var stream =
                        System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsStream(
                            image.PixelBuffer
                        )
                )
                    stream.Write(icon.Pixels);
                image.Invalidate();
                iconImages.AddOrUpdate(icon, image);
            }
            holder.Children.Clear();
            holder.Children.Add(
                new Image
                {
                    Source = image,
                    Width = size ?? settings.IconSize,
                    Height = size ?? settings.IconSize,
                }
            );
        }
        catch (Exception error) when (UiFailureBudget.IsRecoverable(error))
        {
            // Shell icon providers can surface different HRESULTs; retain the vector fallback.
            BackgroundDiagnostics.Record("shell-icon", error);
        }
    }

    void PositionDock()
    {
        var size = AppWindow.Size;
        int gap = (int)(settings.EdgeDistance * Native.Dpi(this));
        reservation?.Update(
            DockReservation.Enabled(settings.ReserveSpace, settings.AutoHide),
            DockBounds,
            settings.Edge == Edge.Top,
            DockReservation.Thickness(size.Height, gap, DockBounds.Height)
        );
        var a = DockWorkArea;
        var position = new PointInt32(
            a.X + (a.Width - size.Width) / 2,
            settings.Edge == Edge.Top ? a.Y + gap : a.Y + a.Height - size.Height - gap
        );
        if (reservation?.Active == true && reservation.Band is { } band)
            position = new PointInt32(
                band.X + (band.Width - size.Width) / 2,
                settings.Edge == Edge.Top ? band.Y + gap : band.Y + band.Height - size.Height - gap
            );
        if (dockBehavior != null)
            dockBehavior.Place(position);
        else
            AppWindow.Move(position);
    }

    void Tick(bool immediate = true)
    {
        if (closing)
            return;
        long tickStarted = Stopwatch.GetTimestamp();
        try
        {
            CheckMonitorTopology();
            WindowDiagnostics.Write(this, shell, panel, background.RunningCount);
            ticks.Tick(immediate);
        }
        finally
        {
            RuntimeHealth.Tick(Stopwatch.GetElapsedTime(tickStarted).TotalMilliseconds);
        }
        SampleEndurance();
    }

    void ShiftWidget(string id, int delta)
    {
        if (WidgetOrder.MoveTo(settings.Widgets, id, settings.Widgets.IndexOf(id) + delta))
        {
            Save();
            BuildDock();
        }
    }

    void MoveWidget(string id, string target, bool after)
    {
        if (WidgetOrder.MoveRelative(settings.Widgets, id, target, after))
        {
            Save();
            BuildDock();
        }
    }

    void ShowPage(
        string id,
        string title,
        string description,
        UIElement body,
        bool wide = false,
        Control? initialFocus = null
    )
    {
        if (closing)
            return;
        title = CoreText.PageTitle(id, title);
        ReleaseLivePanel();
        if (panel == null)
        {
            panel = new PanelWindow(ConfigureKeyboard);
            panel.Dismissed += restoreFocus =>
            {
                ReleaseLivePanel();
                if (restoreFocus)
                    RestoreDockFocus();
            };
            panel.Closed += (_, _) =>
            {
                ReleaseLivePanel();
                panel = null;
            };
        }
        dockBehavior?.Reveal();
        double? anchorX = null;
        try
        {
            if (activeAnchor?.XamlRoot != null && activeAnchor.XamlRoot == shell.XamlRoot)
            {
                var point = activeAnchor
                    .TransformToVisual(shell)
                    .TransformPoint(new Windows.Foundation.Point(activeAnchor.ActualWidth / 2, 0));
                anchorX = AppWindow.Position.X + point.X * Native.Dpi(this);
            }
        }
        catch (Exception e)
            when (e
                    is ArgumentException
                        or InvalidOperationException
                        or System.Runtime.InteropServices.COMException
            ) { }
        ConfigurePageBack(id);
        Native.Style(panel, settings.AlwaysOnTop);
        panel.ShowPage(
            id,
            title,
            description,
            body,
            this,
            DockWorkArea,
            wide,
            anchorX,
            settings.Scale,
            openingPanelFromDock,
            initialFocus
        );
    }

    void ShowMessage(string title, string message)
    {
        messageReturn = PageAction(panel?.PageId ?? "")
            ?? PageAction(PanelNavigation.Parent(panel?.PageId ?? "") ?? PageIds.Settings)
            ?? ShowSettings;
        ShowPage(PageIds.Message, title, "BRISA", Ui.Text(message, 14));
    }

    /// <summary>
    /// Opens <paramref name="target"/>. A failed pinned shortcut suggests re-adding it; other
    /// targets (addresses, Windows pages, folders and files) say what could not be opened.
    /// </summary>
    void Launch(string target, bool shortcut = true)
    {
        if (TryLaunch(target))
            return;
        ShowMessage(
            "No se pudo abrir",
            shortcut
                ? "El acceso ya no está disponible. Puedes quitarlo y añadirlo de nuevo."
                : SearchTarget.Classify(target).Kind switch
                {
                    SearchTargetKind.Address =>
                        "Windows no ha podido abrir la dirección en el navegador predeterminado.",
                    SearchTargetKind.Shell
                        when target.StartsWith(
                            "ms-settings:",
                            StringComparison.OrdinalIgnoreCase
                        ) => "Windows no ha podido abrir Configuración.",
                    SearchTargetKind.Shell => "Windows no ha podido abrir esa ubicación.",
                    SearchTargetKind.Path => "La carpeta o el archivo ya no está disponible.",
                    _ => "Windows no ha podido abrirlo.",
                }
        );
    }

    bool TryLaunch(string target)
    {
        try
        {
            if (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                target = AppLaunchers.PreferredTarget(target);
            using var process =
                AppTargets.AppId(target) != null
                    ? Process.Start(
                        new ProcessStartInfo("explorer.exe")
                        {
                            Arguments = "\"" + target + "\"",
                            UseShellExecute = true,
                        }
                    )
                    : Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
            return true;
        }
        catch (Exception error)
            when (error
                    is System.ComponentModel.Win32Exception
                        or InvalidOperationException
                        or ArgumentException
                        or System.Runtime.InteropServices.COMException
            )
        {
            return false;
        }
    }

    async Task AddAppAsync()
    {
        if (appLibrary.PickingShortcut)
            return;
        appLibrary.PickingShortcut = true;
        try
        {
            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            picker.FileTypeFilter.Add("*");
            var file = await PickForPanel(picker, () => picker.PickSingleFileAsync());
            if (file != null && !closing)
            {
                if (settings.Apps.Count >= 20)
                {
                    ShowMessage(
                        "Dock completo",
                        "Puedes añadir hasta 20 accesos. Quita alguno antes de añadir otro."
                    );
                    return;
                }
                if (
                    appLibrary.PinApplication(
                        System.IO.Path.GetFileNameWithoutExtension(file.Name),
                        file.Path
                    )
                )
                    ShowAppsManager();
                else
                    ShowMessage(
                        "Acceso ya fijado",
                        "Este acceso ya está guardado en Aplicaciones y carpetas. Allí puedes mostrar la sección en el dock."
                    );
            }
        }
        catch (Exception error)
            when (error
                    is IOException
                        or UnauthorizedAccessException
                        or InvalidOperationException
                        or System.Runtime.InteropServices.COMException
            )
        {
            ShowMessage(
                "No se pudo elegir el archivo",
                "Vuelve a abrir el selector de aplicaciones."
            );
        }
        finally
        {
            appLibrary.PickingShortcut = false;
        }
    }
}
