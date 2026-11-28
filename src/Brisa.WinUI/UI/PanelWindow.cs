using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;
using Windows.System;

namespace Brisa.WinUI;

internal sealed class PanelWindow : Window
{
    readonly Border shell;
    readonly ScrollViewer scroll;
    readonly Grid bodyHost;
    readonly Grid layout;
    readonly Grid header;
    readonly TextBlock heading;
    readonly TextBlock subtitle;
    readonly Button close;
    readonly Button back;
    Action? backAction;
    readonly Border identity;
    readonly DispatcherTimer dismissTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    Microsoft.UI.Xaml.Media.Animation.Storyboard? exitAnimation;
    readonly DispatcherTimer resizeTimer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    PreviewRect resizeFrom,
        resizeTo;
    long resizeStarted;
    double resizeScale;
    bool closed;
    bool active,
        restoreFocusAfterDismiss,
        returningFromPicker;
    int ownedInteractions;
    Window? dockOwner;
    int contentRevision;
    bool backdropLight = Ui.Light;
    bool backdropTranslucent = Ui.Translucent;
    double backdropTint = Ui.TintStrength;
    string backdropColor = Ui.BaseColor;
    bool lastWide;
    RectInt32? lastArea;
    double lastScale;
    int? lastDockY;
    int lastDockHeight;
    readonly PanelAnchor navigationAnchor = new();
    internal ScrollViewer PreviewViewport => scroll;

    /// <summary>
    /// Queues a scroll restore behind the layout pass that <see cref="ShowPage"/> schedules, so the
    /// offset is applied to the settled content height.
    /// </summary>
    internal void RestoreScroll(string id, double offset, Action? settled)
    {
        int revision = contentRevision;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (closed || PageId != id || !AppWindow.IsVisible)
                return;
            // ShowPage re-runs once at low priority for new content; wait for that pass.
            if (revision != contentRevision)
            {
                RestoreScroll(id, offset, settled);
                return;
            }
            scroll.ChangeView(null, offset, null, true);
            settled?.Invoke();
        });
    }

    public string PageId { get; private set; } = "";
    public event Action<bool>? Dismissed;

    public PanelWindow(Action<UIElement>? configureKeyboard = null)
    {
        Title = "Brisa · Tu espacio";
        AppWindow.IsShownInSwitchers = false;
        Native.SetAppIcon(this);
        if (Ui.Translucent)
            SystemBackdrop = new GlassBackdrop(Ui.Light, Ui.TintStrength, Ui.BaseColor);
        layout = new Grid();
        layout.RowDefinitions.Add(new() { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new() { Height = new GridLength(1, GridUnitType.Star) });
        header = new Grid { Padding = new Thickness(24, 24, 24, 16), ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new() { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var titles = Ui.Stack(3);
        heading = Ui.Text("", 21, bold: true);
        subtitle = Ui.Text("", 10, Ui.MutedColor);
        titles.Children.Add(heading);
        titles.Children.Add(subtitle);
        var headingRow = new Grid { ColumnSpacing = 11 };
        headingRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        headingRow.ColumnDefinitions.Add(new());
        identity = new Border
        {
            Width = 36,
            Height = 36,
            CornerRadius = new(11),
            Background = Ui.Brush(Ui.Surface),
            Child = Ui.Glyph("\uE8A9", 18, Ui.Accent),
        };
        headingRow.Children.Add(identity);
        Grid.SetColumn(titles, 1);
        headingRow.Children.Add(titles);
        header.Children.Add(headingRow);
        back = Ui.Button(Ui.Glyph("\uE72B", 16), "Volver", () => backAction?.Invoke());
        back.Width = 36;
        back.Height = 36;
        back.Padding = new Thickness(8);
        back.Visibility = Visibility.Collapsed;
        headingRow.Children.Add(back);
        heading.MaxLines = 2;
        heading.TextTrimming = TextTrimming.CharacterEllipsis;
        close = Ui.Button(Ui.Glyph("\uE8BB", 14), "Cerrar panel", Dismiss);
        close.Padding = new Thickness(9);
        close.VerticalAlignment = VerticalAlignment.Top;
        Grid.SetColumn(close, 1);
        header.Children.Add(close);
        layout.Children.Add(header);
        bodyHost = new Grid { Padding = new Thickness(24, 0, 24, 24) };
        scroll = new ScrollViewer
        {
            Content = bodyHost,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        Grid.SetRow(scroll, 1);
        layout.Children.Add(scroll);
        shell = new Border
        {
            CornerRadius = new CornerRadius(0),
            BorderThickness = new Thickness(0),
            Background = Ui.Brush(Ui.PanelBackground),
            RequestedTheme = Ui.Light ? ElementTheme.Light : ElementTheme.Dark,
            Child = new Viewbox { Child = layout, Stretch = Stretch.Fill },
        };
        shell.TabFocusNavigation = Microsoft.UI.Xaml.Input.KeyboardNavigationMode.Cycle;
        Content = shell;
        configureKeyboard?.Invoke(shell);
        var goBack = new Microsoft.UI.Xaml.Input.KeyboardAccelerator
        {
            Key = VirtualKey.Left,
            Modifiers = VirtualKeyModifiers.Menu,
        };
        goBack.Invoked += (_, e) =>
        {
            if (backAction != null)
            {
                e.Handled = true;
                backAction();
            }
        };
        shell.KeyboardAccelerators.Add(goBack);
        shell.KeyDown += (_, e) =>
        {
            if (e.Key == VirtualKey.Escape)
            {
                e.Handled = true;
                Dismiss();
            }
        };
        Native.Style(this);
        dismissTimer.Tick += (_, _) =>
        {
            dismissTimer.Stop();
            FinishDismiss();
        };
        Activated += (_, e) =>
        {
            active = e.WindowActivationState != WindowActivationState.Deactivated;
            if (!active)
                CheckOutsideDismiss();
        };
        resizeTimer.Tick += (_, _) =>
        {
            double t = Ui.ReducedMotion
                ? 1
                : Math.Clamp(
                    System.Diagnostics.Stopwatch.GetElapsedTime(resizeStarted).TotalMilliseconds
                        / 150,
                    0,
                    1
                );
            double eased = 1 - Math.Pow(1 - t, 3);
            int Mix(int a, int b) => (int)Math.Round(a + (b - a) * eased);
            ApplyBounds(
                new(
                    Mix(resizeFrom.X, resizeTo.X),
                    Mix(resizeFrom.Y, resizeTo.Y),
                    Mix(resizeFrom.Width, resizeTo.Width),
                    Mix(resizeFrom.Height, resizeTo.Height)
                ),
                resizeScale
            );
            if (t >= 1)
                resizeTimer.Stop();
        };
        Closed += (_, _) =>
        {
            closed = true;
            dismissTimer.Stop();
            resizeTimer.Stop();
            exitAnimation?.Stop();
        };
    }

    void Dismiss() => Dismiss(restoreFocus: true);

    void Dismiss(bool restoreFocus)
    {
        if (closed || !AppWindow.IsVisible)
            return;
        if (dismissTimer.IsEnabled)
        {
            restoreFocusAfterDismiss &= restoreFocus;
            return;
        }
        restoreFocusAfterDismiss = restoreFocus;
        ++contentRevision;
        PageId = "";
        resizeTimer.Stop();
        if (Ui.ReducedMotion)
        {
            FinishDismiss();
            return;
        }
        exitAnimation = Ui.Animate(layout, "Opacity", 0, 90);
        dismissTimer.Start();
    }

    void FinishDismiss()
    {
        if (closed)
            return;
        AppWindow.Hide();
        Dismissed?.Invoke(restoreFocusAfterDismiss);
    }

    void CheckOutsideDismiss() =>
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (
                closed
                || active
                || ownedInteractions > 0
                || returningFromPicker
                || !AppWindow.IsVisible
                || Native.ForegroundOwnedBy(this)
            )
                return;
            Dismiss(restoreFocus: false);
        });

    public IDisposable KeepOpenForPicker()
    {
        ownedInteractions++;
        return new PickerInteraction(() =>
        {
            ownedInteractions = Math.Max(0, ownedInteractions - 1);
            if (closed || ownedInteractions != 0)
                return;
            returningFromPicker = true;
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                returningFromPicker = false;
                if (closed || !AppWindow.IsVisible)
                    return;
                // Pickers are owned by the dock. Return to the panel only when
                // Windows returns focus to that owner; never steal another app's focus.
                if (dockOwner != null && Native.IsForeground(dockOwner))
                    Activate();
                else
                    CheckOutsideDismiss();
            });
        });
    }

    sealed class PickerInteraction(Action release) : IDisposable
    {
        Action? completion = release;

        public void Dispose() => Interlocked.Exchange(ref completion, null)?.Invoke();
    }

    void ApplyBounds(PreviewRect bounds, double scale)
    {
        layout.Width = bounds.Width / scale;
        layout.Height = bounds.Height / scale;
        Native.Resize(this, bounds.Width, bounds.Height);
        AppWindow.Move(new PointInt32(bounds.X, bounds.Y));
    }

    static string PageGlyph(string id) =>
        id switch
        {
            PageIds.Claude or PageIds.Chatgpt or PageIds.AiLimits => "\uE99A",
            PageIds.Settings or PageIds.DockSettings or PageIds.LayoutPreferences => "\uE713",
            PageIds.Appearance => "\uE790",
            PageIds.Order => "\uE70F",
            PageIds.Calendar => "\uE787",
            PageIds.Tasks => "\uE73E",
            PageIds.Notes => "\uE70B",
            PageIds.Sound => "\uE767",
            PageIds.Music => "\uE8D6",
            PageIds.Weather => "\uE753",
            PageIds.Timer or PageIds.Stopwatch or PageIds.Focus => "\uE916",
            PageIds.System => "\uE9D9",
            PageIds.Network => "\uE839",
            PageIds.Storage => "\uEDA2",
            PageIds.Battery => "\uE83F",
            PageIds.WorldTime => "\uE774",
            WidgetIds.DayProgress or WidgetIds.MonthProgress or WidgetIds.YearProgress => "\uE787",
            PageIds.Search => "\uE721",
            PageIds.RecycleBin => "\uE74D",
            PageIds.Backups or PageIds.BackupPreview or PageIds.BackupRecovery => "\uE74E",
            PageIds.WindowsSettings => "\uE770",
            PageIds.TaskEditor => "\uE70F",
            PageIds.EventEditor
            or PageIds.CalendarSeries
            or PageIds.CalendarExceptions
            or PageIds.EventArchive
            or PageIds.CalendarImport => "\uE787",
            PageIds.AppsManager
            or PageIds.AppGroup
            or PageIds.GroupEditor
            or PageIds.RecentDocuments => "\uE8B7",
            PageIds.QuotaHistory or PageIds.ClaudeSetup or PageIds.ClaudeDirectConsent => "\uE99A",
            PageIds.Accessibility => "\uE776",
            _ => id.StartsWith(PageIds.FolderStackPrefix) ? "\uE8B7" : "\uE8A9",
        };

    public void RefreshMaterial()
    {
        if (closed)
            return;
        bool translucent = Ui.Translucent;
        if (
            backdropLight != Ui.Light
            || backdropTranslucent != translucent
            || backdropTint != Ui.TintStrength
            || backdropColor != Ui.BaseColor
        )
        {
            if (
                translucent
                && SystemBackdrop is GlassBackdrop existing
                && existing.Matches(Ui.Light, Ui.BaseColor)
            )
                existing.UpdateTint(Ui.TintStrength);
            else
                SystemBackdrop = translucent
                    ? new GlassBackdrop(Ui.Light, Ui.TintStrength, Ui.BaseColor)
                    : null;
            backdropLight = Ui.Light;
            backdropTranslucent = translucent;
            backdropTint = Ui.TintStrength;
            backdropColor = Ui.BaseColor;
        }
        shell.RequestedTheme = Ui.Light ? ElementTheme.Light : ElementTheme.Dark;
        shell.Background = Ui.Brush(translucent ? Ui.PanelBackground : Ui.BaseColor);
        identity.Child = Ui.Glyph(PageGlyph(PageId ?? ""), 18, Ui.Accent);
        identity.Background = Ui.Brush(Ui.Surface);
        heading.Foreground = Ui.Brush(Ui.TextColor);
        subtitle.Foreground = Ui.Brush(Ui.MutedColor);
        close.Content = Ui.Glyph("\uE8BB", 14);
        close.Background = Ui.Brush(Ui.Surface);
        back.Content = Ui.Glyph("\uE72B", 16);
        back.Background = Ui.Brush(Ui.Surface);
    }

    public void SetBackNavigation(Action? action, string label)
    {
        backAction = action;
        back.Visibility = action == null ? Visibility.Collapsed : Visibility.Visible;
        identity.Visibility = action == null ? Visibility.Visible : Visibility.Collapsed;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(back, label);
        ToolTipService.SetToolTip(back, label);
    }

    public void ShowPage(
        string id,
        string title,
        string description,
        UIElement content,
        Window dock,
        RectInt32 area,
        bool wide = false,
        double? anchorX = null,
        double userScale = 1,
        bool newInteraction = false,
        Control? initialFocus = null
    )
    {
        if (closed)
            return;
        dockOwner = dock;
        bool replacement = bodyHost.Children.FirstOrDefault() != content;
        int revision = ++contentRevision;
        bool entering = !AppWindow.IsVisible || PageId != id;
        dismissTimer.Stop();
        resizeTimer.Stop();
        exitAnimation?.Stop();
        layout.Opacity = 1;
        double effectiveScale = Native.Dpi(dock) * Math.Clamp(userScale, .75, 1.25);
        bool preserveFrame =
            !entering
            && !newInteraction
            && lastWide == wide
            && lastArea == area
            && Math.Abs(lastScale - effectiveScale) < .001
            && lastDockY == dock.AppWindow.Position.Y
            && lastDockHeight == dock.AppWindow.Size.Height;
        var previousPosition = AppWindow.Position;
        var previousSize = AppWindow.Size;
        lastWide = wide;
        lastArea = area;
        lastScale = effectiveScale;
        lastDockY = dock.AppWindow.Position.Y;
        lastDockHeight = dock.AppWindow.Size.Height;
        double previousOffset = entering ? 0 : scroll.VerticalOffset;
        PageId = id;
        Title = title + " · Brisa";
        heading.Text = title;
        subtitle.Text = Ui.Context(description);
        subtitle.Visibility = string.Equals(
            title,
            description,
            StringComparison.CurrentCultureIgnoreCase
        )
            ? Visibility.Collapsed
            : Visibility.Visible;
        identity.Child = Ui.Glyph(PageGlyph(id), 18, Ui.Accent);
        identity.Background = Ui.Brush(Ui.Surface);
        heading.Foreground = Ui.Brush(Ui.TextColor);
        subtitle.Foreground = Ui.Brush(Ui.MutedColor);
        close.Content = Ui.Glyph("\uE8BB", 14);
        close.Background = Ui.Brush(Ui.Surface);
        RefreshMaterial();
        if (replacement)
        {
            bodyHost.Children.Clear();
            bodyHost.Children.Add(content);
        }
        var currentArea = Native.WorkArea(this);
        if (currentArea.X != area.X || currentArea.Y != area.Y)
            AppWindow.Move(new PointInt32(area.X + 24, area.Y + 24));
        double logicalWidth = PanelLayout.Width(area.Width, effectiveScale, wide) / effectiveScale;
        double padding = area.Height / effectiveScale < 600 || logicalWidth < 370 ? 16 : 24;
        header.Padding = new Thickness(padding, padding, padding, 12);
        bodyHost.Padding = new Thickness(padding, 0, padding, padding);
        header.Measure(new Windows.Foundation.Size(logicalWidth, double.PositiveInfinity));
        content.Measure(
            new Windows.Foundation.Size(
                Math.Max(1, logicalWidth - padding * 2 - 12),
                double.PositiveInfinity
            )
        );
        var p = dock.AppWindow.Position;
        var s = dock.AppWindow.Size;
        var bounds = navigationAnchor.Place(
            new(area.X, area.Y, area.Width, area.Height),
            new(p.X, p.Y, s.Width, s.Height),
            effectiveScale,
            wide,
            content.DesiredSize.Height + header.DesiredSize.Height + padding,
            anchorX,
            AppWindow.IsVisible,
            newInteraction
        );
        // A rebuilt dock can lose its horizontal anchor. Keep that anchor, but
        // allow asynchronous loading/results pages to grow to their content.
        // The gallery keeps its full frame while adding/removing widgets.
        if (preserveFrame)
            bounds = id is PageIds.Gallery or PageIds.InstalledApps
                ? new(
                    previousPosition.X,
                    previousPosition.Y,
                    previousSize.Width,
                    previousSize.Height
                )
                : new(previousPosition.X, bounds.Y, previousSize.Width, bounds.Height);
        if (
            preserveFrame
            && !Ui.ReducedMotion
            && previousSize.Width == bounds.Width
            && previousSize.Height != bounds.Height
        )
        {
            resizeFrom = new(
                previousPosition.X,
                previousPosition.Y,
                previousSize.Width,
                previousSize.Height
            );
            resizeTo = bounds;
            resizeScale = effectiveScale;
            resizeStarted = System.Diagnostics.Stopwatch.GetTimestamp();
            resizeTimer.Start();
        }
        else
            ApplyBounds(bounds, effectiveScale);
        Activate();
        DispatcherQueue.TryEnqueue(() =>
        {
            if (PageId == id && AppWindow.IsVisible)
            {
                scroll.ChangeView(null, previousOffset, null, true);
                if (entering)
                    FocusInitial(initialFocus);
            }
        });
        if (entering)
            Ui.Enter(layout, bounds.Y < dock.AppWindow.Position.Y ? 7 : -7);
        // Templates (notably expanders and multiline inputs) need one real
        // layout pass before their desired height is reliable.
        if ((replacement || entering) && id != PageIds.Gallery)
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (
                    closed
                    || dismissTimer.IsEnabled
                    || revision != contentRevision
                    || !AppWindow.IsVisible
                    || PageId != id
                    || lastArea != area
                    || bodyHost.Children.FirstOrDefault() != content
                )
                    return;
                content.InvalidateMeasure();
                ShowPage(id, title, description, content, dock, area, wide, anchorX, userScale);
            });
    }

    /// <summary>
    /// Focuses the page's initial element, or the close button when there is none or it cannot
    /// take focus. Programmatic focus keeps the keyboard focus visual when the last input was the
    /// keyboard and avoids it after a pointer click.
    /// </summary>
    void FocusInitial(Control? initial)
    {
        if (initial == null || !initial.IsEnabled || initial.Visibility != Visibility.Visible)
        {
            close.Focus(FocusState.Keyboard);
            return;
        }
        if (initial.Focus(FocusState.Programmatic))
            return;
        if (initial.IsLoaded)
        {
            close.Focus(FocusState.Keyboard);
            return;
        }
        string page = PageId;
        void Loaded(object sender, RoutedEventArgs e)
        {
            initial.Loaded -= Loaded;
            if (
                !closed
                && PageId == page
                && AppWindow.IsVisible
                && !initial.Focus(FocusState.Programmatic)
            )
                close.Focus(FocusState.Keyboard);
        }
        initial.Loaded += Loaded;
    }

    public void Reflow(Window dock, RectInt32 area, double userScale)
    {
        if (AppWindow.IsVisible && bodyHost.Children.Count > 0)
            ShowPage(
                PageId,
                heading.Text,
                subtitle.Text,
                bodyHost.Children[0],
                dock,
                area,
                lastWide,
                userScale: userScale
            );
    }
}
