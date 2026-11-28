using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;
using static Brisa.WinUI.MetricTiles;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    FrameworkElement IDockApplications.BuildAppsTile() => BuildApps();

    void IDockApplications.ShowAppsManager() => ShowAppsManager();

    void IDockApplications.StartWindowChanges() => StartWindowChanges();

    void IDockApplications.StopWindowChanges() => StopWindowChanges();

    IReadOnlyList<RunningApp> runningApps = [];
    readonly List<Action<nint>> appIndicators = [];
    bool readingApps,
        appCatalogReady;
    DateTimeOffset lastAppPoll;
    WindowChanges? windowChanges;
    readonly DispatcherTimer windowBurst = new() { Interval = TimeSpan.FromMilliseconds(150) };
    readonly DispatcherTimer nameBurst = new() { Interval = WindowEvents.NameThrottle };
    long lastNameBurst;
    bool windowChangePending;
    bool appCatalogWarming;
    bool appCatalogRefresh;

    void RegisterApplicationWork()
    {
        periodic.Register(DockTickSlot.ApplicationIndicators, UpdateAppIndicators);
        periodic.Register(DockTickSlot.RunningApplications, PollRunningApps);
        windowBurst.Tick += (_, _) =>
        {
            windowBurst.Stop();
            PollRunningApps();
        };
        nameBurst.Tick += (_, _) =>
        {
            nameBurst.Stop();
            lastNameBurst = clock.GetTimestamp();
            windowChangePending = true;
            PollRunningApps();
        };
    }

    void StartWindowChanges()
    {
        if (windowChanges != null)
            return;
        var changes = new WindowChanges(
            (kind, _) =>
            {
                long now = clock.GetTimestamp();
                if (
                    WindowEvents.Respond(kind, clock.GetElapsedTime(lastNameBurst, now))
                    == WindowEventResponse.Defer
                )
                {
                    // Not marked pending yet, or the one-second poll would read it anyway; the
                    // deferred read marks it when the throttle ends.
                    if (!nameBurst.IsEnabled)
                        nameBurst.Start();
                    return;
                }
                if (kind == WindowEvents.ObjectNameChange)
                    lastNameBurst = now;
                // Any read covers a deferred title change too.
                nameBurst.Stop();
                windowChangePending = true;
                if (!windowBurst.IsEnabled)
                    windowBurst.Start();
            }
        );
        if (!changes.Active)
        {
            BackgroundDiagnostics.Record(
                "window-events-register",
                new System.ComponentModel.Win32Exception()
            );
            changes.Dispose();
            return;
        }
        windowChanges = changes;
        windowChangePending = true;
    }

    void StopWindowChanges()
    {
        windowChanges?.Dispose();
        windowChanges = null;
        windowBurst.Stop();
        nameBurst.Stop();
        windowChangePending = false;
        lastAppPoll = default;
    }

    void UpdateAppIndicators()
    {
        var foreground = DesktopWindows.Foreground;
        foreach (var update in appIndicators)
            update(foreground);
    }

    void PollRunningApps()
    {
        if (widgets.IsActive(WidgetIds.Apps) && !editingDock && !windowBurst.IsEnabled)
            _ = background.RunAsync(WidgetIds.Apps, _ => RefreshAppsAsync(), lifetime.Token);
    }

    async Task RefreshAppsAsync()
    {
        if (
            closing
            || editingDock
            || draggingPinned
            || openDockMenus > 0
            || readingApps
            || !widgets.IsActive(WidgetIds.Apps)
            || (
                !windowChangePending
                && clock.GetLocalNow() - lastAppPoll
                    < TimeSpan.FromSeconds(windowChanges == null ? 2 : 45)
            )
        )
            return;
        readingApps = true;
        windowChangePending = false;
        lastAppPoll = clock.GetLocalNow();
        try
        {
            var next = await Task.Run(DesktopWindows.Read);
            if (lifetime.IsCancellationRequested)
                return;
            if (editingDock || draggingPinned || openDockMenus > 0)
            {
                // Nothing applied: read again once the menu, drag or edit ends instead of waiting
                // for the next window event or the 45-second check.
                windowChangePending = true;
                return;
            }
            bool changed = RunningApps.Signature(next) != RunningApps.Signature(runningApps);
            runningApps = next;
            // The catalog's better launch targets can re-key an application that is still open:
            // rebuild without fading it out.
            bool catalogRefresh = appCatalogRefresh;
            appCatalogRefresh = false;
            if (changed && catalogRefresh)
                RebuildAppsTile();
            else if (changed)
                RebuildAppsTileFading(next);
            WarmAppCatalog();
        }
        finally
        {
            readingApps = false;
        }
    }

    /// <summary>
    /// Reads the installed-application catalog once in the background after the first window
    /// read. It teaches launch targets for updater-managed apps (their Start menu shortcuts), so
    /// the running set is read again afterwards; the first tiles do not wait for it.
    /// </summary>
    void WarmAppCatalog()
    {
        if (appCatalogReady || appCatalogWarming)
            return;
        appCatalogWarming = true;
        _ = background.RunAsync(
            "app-catalog",
            async _ =>
            {
                try
                {
                    await InstalledApplications.Read();
                }
                finally
                {
                    appCatalogWarming = false;
                    appCatalogReady = true;
                }
                appCatalogRefresh = true;
                windowChangePending = true;
                PollRunningApps();
            },
            lifetime.Token
        );
    }

    int appFadeVersion;

    /// <summary>
    /// Rebuilds the application tiles; running-only tiles whose application closed fade out
    /// first (140 ms) instead of vanishing. Instant with reduced motion.
    /// </summary>
    void RebuildAppsTileFading(IReadOnlyList<RunningApp> next)
    {
        var gone = appMotionTargets
            .Where(t =>
                t.Key.StartsWith("running:", StringComparison.Ordinal)
                && t.Tile.IsLoaded
                && !next.Any(a => "running:" + a.Key == t.Key)
            )
            .Select(t => t.Tile)
            .ToArray();
        int version = ++appFadeVersion;
        if (gone.Length == 0 || Ui.ReducedMotion)
        {
            RebuildAppsTile();
            return;
        }
        foreach (var tile in gone)
        {
            tile.IsHitTestVisible = false;
            Ui.Animate(tile, "Opacity", 0, 140);
        }
        var finish = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        finish.Tick += (_, _) =>
        {
            finish.Stop();
            // A later change already rebuilt or is fading: let it finish instead.
            if (!closing && version == appFadeVersion)
                RebuildAppsTile();
        };
        finish.Start();
    }

    void RebuildAppsTile()
    {
        var host = row
            .Children.OfType<Border>()
            .FirstOrDefault(b => b.Tag as string == WidgetIds.Apps);
        if (host == null || editingDock || draggingPinned || openDockMenus > 0)
            return;
        var previousApps = CaptureAppPositions();
        // Focus inside the old tiles would otherwise jump to the next widget when they are
        // replaced: keep it on the same application (or the first one) instead.
        var focused =
            host.XamlRoot == null
                ? null
                : Microsoft.UI.Xaml.Input.FocusManager.GetFocusedElement(host.XamlRoot);
        string? focusedKey = appMotionTargets
            .FirstOrDefault(t => ReferenceEquals(t.Tile, focused))
            .Key;
        // Only while the dock is the active window: focusing a control of an inactive dock
        // activates it, which would dismiss an open panel (closing one window from the previews
        // panel rebuilds these tiles while the panel has focus).
        bool focusInside =
            dockActive && (focusedKey != null || IsInside(focused as DependencyObject, host));
        StopEditorTransitions();
        pinnedTargets.Clear();
        appMotionTargets.Clear();
        building = true;
        host.Child = ConfigureDockTile(
            widgets.BuildTile(Definition(WidgetIds.Apps)),
            WidgetIds.Apps
        );
        SizeDock();
        AnimateWidgetPositions(new Dictionary<string, double>(), previousApps);
        if (
            focusInside
            && (
                appMotionTargets.FirstOrDefault(t => t.Key == focusedKey).Tile
                ?? appMotionTargets.FirstOrDefault().Tile
                ?? Microsoft.UI.Xaml.Input.FocusManager.FindFirstFocusableElement(host)
            )
                is Control target
        )
            Ui.FocusSoon(target);
    }

    static bool IsInside(DependencyObject? element, DependencyObject container)
    {
        for (
            var current = element;
            current != null;
            current = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(current)
        )
            if (ReferenceEquals(current, container))
                return true;
        return false;
    }

    FrameworkElement BuildApps()
    {
        appIndicators.Clear();
        var apps = Ui.Stack(8, true);
        var represented = new HashSet<string>();
        foreach (string entry in PinnedLayout.Visible(settings))
        {
            if (entry.StartsWith("group:", StringComparison.Ordinal))
            {
                var collection = settings.AppGroups.First(g => "group:" + g.Id == entry);
                apps.Children.Add(GroupTile(collection));
                // Resolve each member once (it may read a shortcut file), not once per app.
                var members = GroupMembers(collection)
                    .Select(m => ShortcutIdentity.Resolve(m.Target))
                    .ToArray();
                foreach (
                    var match in runningApps.Where(a =>
                        members.Any(target => RunningApps.Matches(target, a))
                    )
                )
                    represented.Add(match.Key);
                continue;
            }
            var shortcut = settings.Apps.First(a => "app:" + a.Id == entry);
            string resolved = ShortcutIdentity.Resolve(shortcut.Target);
            var group = RunningApps.ForTarget(resolved, runningApps);
            foreach (var match in runningApps.Where(a => RunningApps.Matches(resolved, a)))
                represented.Add(match.Key);
            AddAppTile(shortcut.Name, shortcut.Target, group?.Key, shortcut);
        }
        var unpinned = settings.ShowRunningApps
            ? runningApps.Where(a => !represented.Contains(a.Key)).ToArray()
            : [];
        if (unpinned.Length > 0)
            apps.Children.Add(
                new Border
                {
                    Width = 1,
                    Height = 24,
                    Margin = new Thickness(5, 0, 5, 0),
                    Background = Ui.Brush(Ui.MutedColor),
                    Opacity = .35,
                }
            );
        foreach (var group in unpinned)
            AddAppTile(group.Name, group.LaunchTarget, group.Key, null);
        // With nothing pinned or running, the add tile says what it is for.
        bool empty = apps.Children.Count == 0;
        object addContent = Ui.Glyph("\uE710", 16, Ui.MutedColor);
        if (empty)
        {
            var label = Ui.Stack(6, true);
            label.VerticalAlignment = VerticalAlignment.Center;
            label.Children.Add((UIElement)addContent);
            var caption = Ui.Text("A\u00f1adir aplicaciones", 12, Ui.MutedColor);
            caption.VerticalAlignment = VerticalAlignment.Center;
            label.Children.Add(caption);
            addContent = label;
        }
        var add = Tile(
            (UIElement)addContent,
            "A\u00f1adir aplicaci\u00f3n",
            appLibrary.ShowInstalledApps,
            empty ? 150 : 30
        );
        var addMenu = new MenuFlyout();
        var choose = new MenuFlyoutItem
        {
            Text = "Elegir archivo o acceso…",
            Icon = Ui.Glyph("\uE8E5", 16),
        };
        choose.Click += async (_, _) =>
            await ((App)Application.Current).RunUiActionAsync(AddAppAsync);
        addMenu.Items.Add(choose);
        var folderItem = new MenuFlyoutItem
        {
            Text = "Añadir carpeta…",
            Icon = Ui.Glyph("\uE8B7", 16),
        };
        folderItem.Click += async (_, _) =>
            await ((App)Application.Current).RunUiActionAsync(appLibrary.AddFolderShortcutAsync);
        addMenu.Items.Add(folderItem);
        var organize = new MenuFlyoutItem
        {
            Text = "Organizar aplicaciones y grupos",
            Icon = Ui.Glyph("\uE8F1", 16),
        };
        organize.Click += (_, _) => ShowAppsManager();
        addMenu.Items.Add(organize);
        AttachAppMenu(add, addMenu);
        apps.Children.Add(add);
        return new Border { Child = apps };

        void AddAppTile(string name, string target, string? key, AppShortcut? shortcut)
        {
            var holder = new Grid { Width = settings.IconSize, Height = settings.IconSize };
            holder.Children.Add(
                Ui.Glyph(
                    shortcut?.Folder == true || shortcut?.Id == "files" ? "\uE8B7" : "\uE8A5",
                    30,
                    shortcut?.Folder == true || shortcut?.Id == "files"
                        ? Ui.Palette.FilesShortcutGlyph
                        : Ui.Palette.ShortcutGlyph
                )
            );
            _ = LoadIconAsync(holder, target);
            var content = new Grid { Width = settings.IconSize, Height = 52 };
            holder.VerticalAlignment = VerticalAlignment.Center;
            holder.Margin = new Thickness(0, 0, 0, 6);
            content.Children.Add(holder);
            var indicator = new Border
            {
                Width = 5,
                Height = 4,
                CornerRadius = new CornerRadius(2),
                Background = Ui.MeterInk(Ui.Palette.ApplicationBadge),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Bottom,
                Visibility = key == null ? Visibility.Collapsed : Visibility.Visible,
            };
            content.Children.Add(indicator);
            string resolvedTarget = ShortcutIdentity.Resolve(target);
            IReadOnlyList<RunningApp>? observed = null;
            RunningApp? cachedApp = null;
            RunningApp? CurrentApp()
            {
                if (ReferenceEquals(observed, runningApps))
                    return cachedApp;
                observed = runningApps;
                return cachedApp =
                    shortcut == null
                        ? runningApps.FirstOrDefault(a => a.Key == key)
                        : RunningApps.ForTarget(resolvedTarget, runningApps);
            }
            nint beforeClick = DesktopWindows.Foreground;
            void ActivateApp()
            {
                if (shortcut?.Folder == true)
                {
                    appLibrary.ShowFolderStack(target);
                    return;
                }
                var current = CurrentApp();
                if (current == null)
                    Launch(target);
                else if (current.Windows.Count == 1)
                    SwitchToWindow(current.Windows[0], true, beforeClick);
                else
                    ShowAppWindows(current, target);
            }
            var button = Tile(content, name, ActivateApp, settings.IconSize + 20);
            // Running state is not only the mark under the icon: the help text and the tooltip
            // say it too. Tiles are rebuilt when the set of windows changes.
            if (key != null && CurrentApp() is { } running)
            {
                string state =
                    "en ejecución"
                    + (
                        running.Windows.Count > 1
                            ? ", " + Ui.Count(running.Windows.Count, "ventana", "ventanas")
                            : ""
                    );
                Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(
                    button,
                    char.ToUpper(state[0], Ui.Spanish) + state[1..]
                );
                if (Ui.HoverNames)
                    ToolTipService.SetToolTip(button, name + " · " + state);
            }
            appMotionTargets.Add(
                (button, shortcut == null ? "running:" + key : "app:" + shortcut.Id)
            );
            void RememberForeground()
            {
                nint foreground = DesktopWindows.Foreground;
                if (runningApps.Any(a => a.Windows.Any(w => w.Handle == foreground.ToInt64())))
                    beforeClick = foreground;
            }
            button.PointerEntered += (_, _) => RememberForeground();
            button.PointerPressed += (_, _) => RememberForeground();
            button.Background = Ui.Brush(settings.AppCards ? Ui.Surface : DockColors.Transparent);
            if (key != null)
            {
                double shownWidth = 5;
                appIndicators.Add(foreground =>
                {
                    var current = CurrentApp();
                    double width =
                        current?.Windows.Any(w => w.Handle == foreground.ToInt64()) == true
                            ? 16
                            : 5;
                    if (width == shownWidth)
                        return;
                    shownWidth = width;
                    // The foreground app's mark widens; one short ease, instant with reduced
                    // motion or before the tile is shown.
                    if (indicator.IsLoaded)
                        Ui.Animate(indicator, "Width", width, 120);
                    else
                        indicator.Width = width;
                });
            }
            var menu = new MenuFlyout();
            void Item(string text, Action action)
            {
                var item = new MenuFlyoutItem
                {
                    Text = text,
                    Icon = Ui.Glyph(AppMenuGlyph(text), 16),
                };
                item.Click += (_, _) => action();
                menu.Items.Add(item);
            }
            Item(shortcut?.Folder == true ? "Abrir en el Explorador" : "Abrir nuevo", () =>
                Launch(target)
            );
            if (shortcut?.Folder != true)
                Item("Archivos recientes…", () =>
                    appLibrary.ShowRecentDocuments(
                        name,
                        shortcut?.Target,
                        CurrentApp()?.Windows.FirstOrDefault()
                    )
                );
            if (key != null)
                Item("Ver ventanas", () =>
                {
                    if (CurrentApp() is { } current)
                        ShowAppWindows(current, target);
                });
            menu.Items.Add(new MenuFlyoutSeparator());
            if (shortcut != null)
                Item("Editar acceso", () => appLibrary.ShowShortcutEditor(shortcut.Id));
            if (shortcut != null)
            {
                EnablePinnedDrag(button, shortcut.Id, null, () =>
                {
                    activeAnchor = button;
                    ActivateApp();
                });
                Item("Mover a la izquierda", () => MovePinned("app:" + shortcut.Id, -1));
                Item("Mover a la derecha", () => MovePinned("app:" + shortcut.Id, 1));
                Item("Organizar grupos", ShowAppsManager);
                foreach (var collection in settings.AppGroups)
                    Item("Mover a " + collection.Name, () =>
                    {
                        AppGroups.Assign(settings, shortcut.Id, collection.Id);
                        Save();
                        BuildDock();
                    });
                menu.Items.Add(new MenuFlyoutSeparator());
                Item("Desfijar del dock", () => appLibrary.UnpinShortcut(shortcut.Id));
            }
            else
                Item("Fijar en el dock", () =>
                {
                    if (settings.Apps.Count >= 20)
                    {
                        ShowMessage("Dock completo", "Puedes fijar hasta 20 accesos.");
                        return;
                    }
                    appLibrary.PinApplication(name, target);
                });
            AttachAppMenu(button, menu);
            apps.Children.Add(button);
        }
    }

    static string AppMenuGlyph(string text) =>
        text switch
        {
            "Abrir nuevo" or "Abrir en el Explorador" => "\uE8E5",
            "Archivos recientes…" => "\uE81C",
            "Ver ventanas" => "\uE8A7",
            "Editar acceso" or "Editar grupo" => "\uE70F",
            "Mover a la izquierda" => "\uE76B",
            "Mover a la derecha" => "\uE76C",
            "Desfijar del dock" => "\uE77A",
            "Fijar en el dock" => "\uE718",
            _ => "\uE8F1",
        };

    void AttachAppMenu(FrameworkElement target, MenuFlyout menu)
    {
        TrackDockMenu(menu);
        target.ContextRequested += (_, args) =>
        {
            args.Handled = true;
            // A pen held on a tile asks again when it lifts; the open menu stays as it is.
            if (menu.IsOpen)
                return;
            menu.ShowAt(
                target,
                new Microsoft.UI.Xaml.Controls.Primitives.FlyoutShowOptions
                {
                    Placement =
                        settings.Edge == Edge.Top
                            ? Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom
                            : Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Top,
                }
            );
        };
    }

    void ShowAppWindows(string key)
    {
        var app = runningApps.FirstOrDefault(a => a.Key == key);
        if (app == null)
        {
            ShowMessage("Ventanas", "Esta aplicaci\u00f3n ya no tiene ventanas abiertas.");
            return;
        }
        ShowAppWindows(app);
    }

    void ShowAppWindows(RunningApp app, string? launchTarget = null)
    {
        var body = Ui.Stack(12);
        var grid = new Grid { ColumnSpacing = 12, RowSpacing = 12 };
        // The column count (and the panel width) stays while the panel is open, so closing a
        // window does not move the panel.
        int columns = app.Windows.Count > 1 ? 2 : 1;
        bool wide = columns > 1;
        for (int column = 0; column < columns; column++)
            grid.ColumnDefinitions.Add(new());
        var cards = new List<(Border Card, Button Activate)>();
        static string Count(int windows) =>
            (windows == 1 ? "1 VENTANA" : $"{windows} VENTANAS") + " \u00B7 VISTAS PREVIAS";
        void Arrange()
        {
            int rows = (cards.Count + columns - 1) / columns;
            while (grid.RowDefinitions.Count > rows)
                grid.RowDefinitions.RemoveAt(grid.RowDefinitions.Count - 1);
            while (grid.RowDefinitions.Count < rows)
                grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            for (int index = 0; index < cards.Count; index++)
            {
                Grid.SetColumn(cards[index].Card, index % columns);
                Grid.SetRow(cards[index].Card, index / columns);
            }
        }
        void Remove(Border card, WindowThumbnail thumbnail)
        {
            if (!cards.Exists(c => c.Card == card))
                return;
            // DWM draws the preview above the panel and ignores XAML opacity: release it first.
            thumbnail.Release();
            card.IsHitTestVisible = false;
            var fade = Ui.Animate(card, "Opacity", 0, 160);
            fade.Completed += (_, _) =>
            {
                int index = cards.FindIndex(c => c.Card == card);
                if (index < 0)
                    return;
                cards.RemoveAt(index);
                grid.Children.Remove(card);
                if (panel?.PageId != PageIds.AppWindows || closing)
                    return;
                if (cards.Count == 0)
                {
                    panel?.AppWindow.Hide();
                    return;
                }
                Arrange();
                // Same body: the header and size update in place, the panel does not move.
                ShowPage(PageIds.AppWindows, app.Name, Count(cards.Count), body, wide);
                Ui.FocusSoon(cards[Math.Min(index, cards.Count - 1)].Activate);
            };
        }
        foreach (var window in app.Windows)
        {
            var content = Ui.Stack(8);
            var thumbnail = new WindowThumbnail(() => panel, window);
            var title = Ui.Text(window.Title, 12, bold: true);
            title.MaxLines = 2;
            title.TextTrimming = Microsoft.UI.Xaml.TextTrimming.CharacterEllipsis;
            // The preview and title also activate the window with the pointer; keyboard and
            // screen-reader users have the "Activar" button below, so this one stays out of
            // the tab order and the accessibility tree.
            var preview = Ui.Stack(8);
            preview.Children.Add(thumbnail);
            preview.Children.Add(title);
            var previewButton = new Button
            {
                Content = preview,
                Padding = new Thickness(0),
                BorderThickness = new Thickness(0),
                Background = Ui.Brush(DockColors.Transparent),
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsTabStop = false,
            };
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(
                previewButton,
                Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw
            );
            previewButton.Click += (_, _) =>
                ((App)Application.Current).RunUiAction(() => SwitchToWindow(window, false, 0));
            content.Children.Add(previewButton);
            var controls = new Grid { ColumnSpacing = 6 };
            controls.ColumnDefinitions.Add(new());
            controls.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var activate = Ui.Button(
                "Activar",
                "Activar " + window.Title,
                () => SwitchToWindow(window, false, 0),
                true
            );
            controls.Children.Add(activate);
            Border? card = null;
            var close = Ui.Button(Ui.Glyph("\uE8BB", 12), "Cerrar " + window.Title, () =>
            {
                if (!DesktopWindows.RequestClose(window))
                    ShowMessage("Ventana cerrada", "Esta ventana ya no est\u00e1 disponible.");
                else if (card != null)
                {
                    // The window may still ask to save; the next window event refreshes the dock.
                    windowChangePending = true;
                    Remove(card, thumbnail);
                }
            });
            Grid.SetColumn(close, 1);
            controls.Children.Add(close);
            content.Children.Add(controls);
            card = Ui.Card(content, 12);
            cards.Add((card, activate));
            grid.Children.Add(card);
        }
        Arrange();
        body.Children.Add(grid);
        body.Children.Add(
            Ui.Text(
                "Las vistas previas dependen de Windows. Las ventanas minimizadas o protegidas pueden mostrar su \u00faltimo fotograma o no ofrecer imagen.",
                11,
                Ui.MutedColor
            )
        );
        body.Children.Add(
            Ui.Button("Abrir nueva instancia", "Abrir nueva instancia", () =>
                Launch(launchTarget ?? app.LaunchTarget)
            )
        );
        ShowPage(PageIds.AppWindows, app.Name, Count(app.Windows.Count), body, wide);
    }

    void SwitchToWindow(AppWindowInfo window, bool toggle, nint foreground)
    {
        panel?.AppWindow.Hide();
        if (!DesktopWindows.Activate(window, toggle, foreground))
            ShowMessage(
                "No se pudo activar",
                "Windows no ha permitido activar esa ventana o ya se ha cerrado. Vuelve a intentarlo desde el dock."
            );
    }
}
