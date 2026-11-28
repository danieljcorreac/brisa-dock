using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

public sealed partial class MainWindow
{
    bool appAppearanceExpanded;

    FrameworkElement AppIconSizeOptions(Action refresh) =>
        ChoiceUi.Group(
            3,
            new[] { ("Pequeños", 30), ("Medianos", 38), ("Grandes", 46) }.Select(option =>
                ChoiceUi.Card(
                    option.Item1,
                    "",
                    Ui.Glyph("\uE8A5", option.Item2, Ui.Accent),
                    settings.IconSize == option.Item2,
                    () =>
                    {
                        settings.IconSize = option.Item2;
                        Save();
                        BuildDock();
                        refresh();
                    }
                )
            )
        );

    static string GroupColor(string accent) => DockColors.GroupAccent(accent);

    IEnumerable<AppShortcut> GroupMembers(AppGroup group) =>
        group
            .AppIds.Select(id => settings.Apps.FirstOrDefault(a => a.Id == id))
            .OfType<AppShortcut>();

    Button GroupTile(AppGroup group)
    {
        var frame = new Grid { Width = settings.IconSize, Height = 52 };
        var preview = new Grid
        {
            Width = settings.IconSize,
            Height = settings.IconSize,
            Padding = new Thickness(4),
            CornerRadius = new CornerRadius(10),
            Background = Ui.Brush(GroupColor(group.Accent)),
        };
        for (int i = 0; i < 2; i++)
        {
            preview.ColumnDefinitions.Add(new());
            preview.RowDefinitions.Add(new());
        }
        var members = GroupMembers(group).ToArray();
        var identities = members.Select(m => ShortcutIdentity.Resolve(m.Target)).ToArray();
        int cell = 0;
        foreach (var app in members.Take(4))
        {
            var icon = new Grid
            {
                Width = (settings.IconSize - 10) / 2d,
                Height = (settings.IconSize - 10) / 2d,
            };
            icon.Children.Add(Ui.Glyph("\uE8A5", 12, DockColors.FolderGroupGlyph));
            _ = LoadIconAsync(icon, app.Target, (settings.IconSize - 10) / 2d);
            Grid.SetColumn(icon, cell % 2);
            Grid.SetRow(icon, cell / 2);
            preview.Children.Add(icon);
            cell++;
        }
        if (members.Length == 0)
        {
            var glyph = Ui.Glyph("\uE8F1", 22, DockColors.FolderGroupGlyph);
            Grid.SetColumnSpan(glyph, 2);
            Grid.SetRowSpan(glyph, 2);
            preview.Children.Add(glyph);
        }
        preview.VerticalAlignment = VerticalAlignment.Center;
        preview.Margin = new Thickness(0, 0, 0, 6);
        frame.Children.Add(preview);
        var indicator = new Border
        {
            Height = 4,
            Width = 5,
            CornerRadius = new CornerRadius(2),
            Background = Ui.MeterInk(GroupColor(group.Accent)),
            VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        frame.Children.Add(indicator);
        // The members' windows are worked out once per running set, not every second.
        IReadOnlyList<RunningApp>? observed = null;
        HashSet<long> windows = [];
        double shownWidth = 5;
        appIndicators.Add(foreground =>
        {
            if (!ReferenceEquals(observed, runningApps))
            {
                observed = runningApps;
                windows = runningApps
                    .Where(a => identities.Any(target => RunningApps.Matches(target, a)))
                    .SelectMany(a => a.Windows)
                    .Select(w => w.Handle)
                    .ToHashSet();
                var visibility = windows.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
                if (indicator.Visibility != visibility)
                    indicator.Visibility = visibility;
            }
            double width = windows.Contains(foreground.ToInt64()) ? 16 : 5;
            if (width == shownWidth)
                return;
            shownWidth = width;
            if (indicator.IsLoaded)
                Ui.Animate(indicator, "Width", width, 120);
            else
                indicator.Width = width;
        });
        // Show the running state with the new tile rather than on the next tick.
        appIndicators[^1](DesktopWindows.Foreground);
        var tile = Tile(
            frame,
            $"Grupo {group.Name} \u00b7 {members.Length} accesos",
            () => ShowAppGroup(group.Id),
            settings.IconSize + 20
        );
        appMotionTargets.Add((tile, "group:" + group.Id));
        tile.Background = Ui.Brush(settings.AppCards ? Ui.Surface : DockColors.Transparent);
        var menu = new MenuFlyout();
        void Item(string label, Action action)
        {
            var entry = new MenuFlyoutItem
            {
                Text = label,
                Icon = Ui.Glyph(AppMenuGlyph(label), 16),
            };
            entry.Click += (_, _) => action();
            menu.Items.Add(entry);
        }
        Item("Editar grupo", () => ShowGroupEditor(group.Id));
        Item("Mover a la izquierda", () => ShiftGroup(group.Id, -1));
        Item("Mover a la derecha", () => ShiftGroup(group.Id, 1));
        menu.Items.Add(new MenuFlyoutSeparator());
        Item("Deshacer grupo", () =>
        {
            settings.AppGroups.RemoveAll(g => g.Id == group.Id);
            Save();
            BuildDock();
        });
        EnablePinnedDrag(tile, null, group.Id);
        AttachAppMenu(tile, menu);
        return tile;
    }

    void ShiftGroup(string id, int direction)
    {
        MovePinned("group:" + id, direction);
    }

    void MovePinned(string id, int direction)
    {
        if (PinnedLayout.Move(settings, id, direction))
        {
            Save();
            BuildDock();
        }
    }

    void ShowAppGroup(string id)
    {
        var group = settings.AppGroups.FirstOrDefault(g => g.Id == id);
        if (group == null)
            return;
        var body = Ui.Stack(14);
        var members = GroupMembers(group).ToArray();
        var grid = new Grid { ColumnSpacing = 10, RowSpacing = 10 };
        grid.ColumnDefinitions.Add(new());
        grid.ColumnDefinitions.Add(new());
        int index = 0;
        foreach (var app in members)
        {
            if (index % 2 == 0)
                grid.RowDefinitions.Add(new() { Height = GridLength.Auto });
            var card = Ui.Stack(7);
            card.HorizontalAlignment = HorizontalAlignment.Center;
            var icon = new Grid { Width = 36, Height = 36 };
            icon.Children.Add(Ui.Glyph("\uE8A5", 26, GroupColor(group.Accent)));
            _ = LoadIconAsync(icon, app.Target, 36);
            card.Children.Add(icon);
            var name = Ui.Text(app.Name, 13, bold: true);
            name.TextAlignment = TextAlignment.Center;
            card.Children.Add(name);
            var running = RunningApps.ForTarget(ShortcutIdentity.Resolve(app.Target), runningApps);
            card.Children.Add(
                Ui.Text(
                    running == null ? "Abrir" : $"{running.Windows.Count} ventanas",
                    10,
                    Ui.MutedColor
                )
            );
            var button = Ui.Button(card, "Abrir " + app.Name, () =>
            {
                if (app.Folder)
                {
                    appLibrary.ShowFolderStack(app.Target);
                    return;
                }
                var current = RunningApps.ForTarget(
                    ShortcutIdentity.Resolve(app.Target),
                    runningApps
                );
                if (current == null)
                {
                    panel?.AppWindow.Hide();
                    Launch(app.Target);
                }
                else if (current.Windows.Count == 1)
                    SwitchToWindow(current.Windows[0], false, 0);
                else
                    ShowAppWindows(current, app.Target);
            });
            Grid.SetColumn(button, index % 2);
            Grid.SetRow(button, index / 2);
            grid.Children.Add(button);
            index++;
        }
        body.Children.Add(grid);
        if (members.Length == 0)
            body.Children.Add(
                Ui.Text(
                    "Tu grupo est\u00e1 listo. Elige los accesos que quieres reunir aqu\u00ed.",
                    14,
                    Ui.MutedColor
                )
            );
        body.Children.Add(
            Ui.Button("Editar este grupo", "Editar este grupo", () => ShowGroupEditor(id))
        );
        ShowPage(
            PageIds.AppGroup,
            group.Name,
            $"{Ui.Count(members.Length, "acceso", "accesos")} \u00b7 TU COLECCI\u00d3N",
            body
        );
    }

    /// <summary>
    /// Removes a group and keeps its shortcuts on the dock; the manager offers "Deshacer".
    /// </summary>
    void UngroupApps(string id)
    {
        var group = settings.AppGroups.FirstOrDefault(g => g.Id == id);
        if (group == null)
            return;
        appLibrary.RememberShortcutState();
        settings.AppGroups.RemoveAll(g => g.Id == id);
        appLibrary.ReportShortcutChange(
            "Se ha deshecho el grupo " + group.Name + ". Sus accesos siguen en el dock.",
            undoable: true
        );
        Save();
        BuildDock();
        ShowAppsManager();
    }

    void ShowAppsManager()
    {
        var body = Ui.Stack(12);
        var locations = new List<TextBlock>();
        var visibility = new ToggleSwitch
        {
            Header = "Mostrar accesos en el dock",
            IsOn = settings.Widgets.Contains(WidgetIds.Apps),
        };
        var visibilityStatus = Ui.Text("", 12, Ui.MutedColor);
        void RefreshVisibility()
        {
            string count = Ui.Count(settings.Apps.Count, "acceso guardado", "accesos guardados");
            visibilityStatus.Text =
                count
                + (
                    visibility.IsOn
                        ? " · Se abren desde la sección Aplicaciones del dock."
                        : " · La sección está oculta; se conservan."
                );
            foreach (var location in locations)
                location.Text = visibility.IsOn
                    ? "En el dock · Editar"
                    : "Guardado · Sección oculta";
        }
        RefreshVisibility();
        visibility.Toggled += (_, _) =>
        {
            if (visibility.IsOn)
                PinnedLayout.EnsureVisible(settings);
            else
                settings.Widgets.Remove(WidgetIds.Apps);
            Save();
            BuildDock();
            RefreshVisibility();
        };
        var visibilityCard = Ui.Stack(8);
        visibilityCard.Children.Add(visibility);
        visibilityCard.Children.Add(visibilityStatus);
        body.Children.Add(Ui.Card(visibilityCard, 12));
        // What just changed, with "Deshacer" after an unpin or ungroup (no confirmation first).
        if (!string.IsNullOrWhiteSpace(appLibrary.ShortcutFeedback))
        {
            var feedback = new Grid { ColumnSpacing = 10 };
            feedback.ColumnDefinitions.Add(new());
            feedback.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            var message = Ui.Text(appLibrary.ShortcutFeedback, 12, Ui.Accent);
            message.VerticalAlignment = VerticalAlignment.Center;
            feedback.Children.Add(message);
            if (appLibrary.CanUndoShortcutChange)
            {
                var undo = Ui.Button(
                    "Deshacer",
                    "Deshacer el último cambio de accesos",
                    appLibrary.UndoShortcutChange
                );
                undo.Padding = new Thickness(12, 6, 12, 6);
                undo.HorizontalAlignment = HorizontalAlignment.Right;
                Grid.SetColumn(undo, 1);
                feedback.Children.Add(undo);
                // Right after unpinning or ungrouping, focus waits on "Deshacer".
                if (appLibrary.TakeFreshFeedback())
                    Ui.FocusSoon(undo);
            }
            body.Children.Add(feedback);
        }
        // Section header with the group action beside it.
        var header = new Grid { ColumnSpacing = 10 };
        header.ColumnDefinitions.Add(new());
        header.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var heading = Ui.Text($"MIS ACCESOS · {settings.Apps.Count}/20", 11, Ui.MutedColor, true);
        heading.VerticalAlignment = VerticalAlignment.Center;
        header.Children.Add(heading);
        var create = Ui.Button("+ Crear grupo", "Crear grupo de accesos", () =>
            ShowGroupEditor(null)
        );
        create.Padding = new Thickness(12, 6, 12, 6);
        create.HorizontalAlignment = HorizontalAlignment.Right;
        create.IsEnabled = settings.AppGroups.Count < 12;
        Grid.SetColumn(create, 1);
        header.Children.Add(create);
        body.Children.Add(header);
        if (settings.Apps.Count == 0 && settings.AppGroups.Count == 0)
            body.Children.Add(
                Ui.Text(
                    "Aún no has fijado accesos. Explora las aplicaciones o añade una carpeta.",
                    13,
                    Ui.MutedColor
                )
            );
        else
        {
            body.Children.Add(
                Ui.Text(
                    "Arrastra desde los puntos para ordenar y pulsa un nombre para editarlo. Un grupo reúne varios accesos en un icono; al desagruparlo, sus accesos vuelven a la barra.",
                    12,
                    Ui.MutedColor
                )
            );
            body.Children.Add(BuildShortcutList(visibility, locations));
        }
        body.Children.Add(
            Ui.Button(
                "Explorar aplicaciones",
                "Buscar aplicaciones instaladas",
                appLibrary.ShowInstalledApps,
                true
            )
        );
        // Less frequent ways to add a shortcut.
        var more = Ui.Stack(8);
        more.Children.Add(
            Ui.ButtonAsync(
                "Elegir archivo o acceso…",
                "Añadir aplicación o archivo al dock",
                AddAppAsync
            )
        );
        more.Children.Add(
            Ui.ButtonAsync(
                "Añadir carpeta…",
                "Añadir carpeta con vista rápida",
                appLibrary.AddFolderShortcutAsync
            )
        );
        void Quick(string label, string target)
        {
            bool pinned = appLibrary.IsPinned(target);
            var button = Ui.Button(
                label + (pinned ? " · Añadido" : " · Añadir"),
                "Añadir acceso a " + label,
                () =>
                {
                    if (appLibrary.PinApplication(label, target))
                        ShowAppsManager();
                }
            );
            button.IsEnabled = !pinned && settings.Apps.Count < 20;
            more.Children.Add(button);
        }
        Quick("Explorador de archivos", "explorer.exe");
        Quick("Calculadora", "calc.exe");
        more.Children.Add(
            Ui.Button(
                "Buscar Google Chrome",
                "Buscar Chrome entre las aplicaciones instaladas",
                () => appLibrary.SearchInstalledApps("Chrome")
            )
        );
        body.Children.Add(
            new Expander
            {
                Header = "Más formas de añadir",
                Content = more,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            }
        );
        var appearance = Ui.Stack(10);
        appearance.Children.Add(AppIconSizeOptions(ShowAppsManager));
        var cards = new ToggleSwitch
        {
            Header = "Tarjetas detrás de los iconos",
            IsOn = settings.AppCards,
        };
        cards.Toggled += (_, _) =>
        {
            settings.AppCards = cards.IsOn;
            Save();
            BuildDock();
        };
        appearance.Children.Add(cards);
        var running = new ToggleSwitch
        {
            Header = "Mostrar también aplicaciones abiertas",
            IsOn = settings.ShowRunningApps,
        };
        running.Toggled += (_, _) =>
        {
            settings.ShowRunningApps = running.IsOn;
            Save();
            BuildDock();
        };
        appearance.Children.Add(running);
        appearance.Children.Add(
            Ui.Text(
                "Las aplicaciones abiertas sin acceso aparecen mientras tengan ventanas. Puedes reunir hasta 20 accesos en un máximo de 12 grupos.",
                11,
                Ui.MutedColor
            )
        );
        var appearanceExpander = new Expander
        {
            Header = "Iconos y aplicaciones abiertas",
            Content = appearance,
            IsExpanded = appAppearanceExpanded,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        appearanceExpander.RegisterPropertyChangedCallback(Expander.IsExpandedProperty, (_, _) =>
            appAppearanceExpanded = appearanceExpander.IsExpanded
        );
        body.Children.Add(appearanceExpander);
        ShowPage(PageIds.AppsManager, "Aplicaciones y carpetas", "MIS ACCESOS · GRUPOS", body);
    }

    void ShowGroupEditor(string? id, IEnumerable<string>? initialMembers = null)
    {
        var group = settings.AppGroups.FirstOrDefault(g => g.Id == id);
        var body = Ui.Stack(12);
        var name = new TextBox
        {
            Header = "Nombre del grupo",
            Text = group?.Name ?? "",
            PlaceholderText = "Trabajo, herramientas, juegos\u2026",
            MaxLength = 28,
            CornerRadius = new CornerRadius(10),
        };
        AutomationProperties.SetName(name, "Nombre del grupo");
        body.Children.Add(name);
        var accent = new ComboBox
        {
            Header = "Color",
            ItemsSource = new[] { "Menta", "Azul", "Melocot\u00f3n", "Violeta", "Rosa" },
            SelectedIndex = Array.IndexOf(AppGroups.Accents, group?.Accent ?? "mint"),
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        body.Children.Add(accent);
        body.Children.Add(
            Ui.Text(
                "Elige accesos fijados. Si uno pertenece a otro grupo, se mover\u00e1 a este al guardar.",
                12,
                Ui.MutedColor
            )
        );
        var selected = new HashSet<string>(group?.AppIds ?? initialMembers?.ToList() ?? []);
        foreach (var app in settings.Apps)
        {
            var owner = settings.AppGroups.FirstOrDefault(g => g.AppIds.Contains(app.Id));
            var label = new Grid { ColumnSpacing = 9 };
            label.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            label.ColumnDefinitions.Add(new());
            label.Children.Add(ShortcutListIcon("app:" + app.Id));
            var title = Ui.Text(
                app.Name + (owner != null && owner.Id != id ? " · " + owner.Name : ""),
                13
            );
            title.MaxLines = 2;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(title, 1);
            label.Children.Add(title);
            var check = new CheckBox
            {
                Content = label,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                IsChecked = selected.Contains(app.Id),
            };
            AutomationProperties.SetName(check, app.Name);
            check.Checked += (_, _) => selected.Add(app.Id);
            check.Unchecked += (_, _) => selected.Remove(app.Id);
            body.Children.Add(check);
        }
        if (settings.Apps.Count == 0)
            body.Children.Add(
                Ui.Text(
                    "Añade primero un acceso desde Aplicaciones y carpetas para poder incluirlo en un grupo.",
                    12,
                    Ui.MutedColor
                )
            );
        var error = Ui.Status(12, Ui.ValidationInk);
        body.Children.Add(error);
        body.Children.Add(
            Ui.Button(
                "Guardar grupo",
                "Guardar grupo",
                () =>
                {
                    if (string.IsNullOrWhiteSpace(name.Text))
                    {
                        error.Text = "Escribe un nombre para el grupo.";
                        name.Focus(FocusState.Programmatic);
                        return;
                    }
                    string groupId = id ?? Guid.NewGuid().ToString("N");
                    if (id == null && settings.AppGroups.Count >= 12)
                    {
                        error.Text = "Ya tienes 12 grupos.";
                        return;
                    }
                    var updated = new AppGroup(
                        groupId,
                        name.Text.Trim(),
                        [],
                        AppGroups.Accents[
                            Math.Clamp(accent.SelectedIndex, 0, AppGroups.Accents.Length - 1)
                        ]
                    );
                    int at = settings.AppGroups.FindIndex(g => g.Id == groupId);
                    if (at < 0)
                        settings.AppGroups.Add(updated);
                    else
                        settings.AppGroups[at] = updated;
                    foreach (string appId in selected)
                        AppGroups.Assign(settings, appId, groupId);
                    Save();
                    BuildDock();
                    ShowAppGroup(groupId);
                },
                true
            )
        );
        body.Children.Add(Ui.Button("Cancelar", "Cancelar cambios del grupo", ShowAppsManager));
        if (group != null)
            body.Children.Add(
                Ui.Button(
                    "Deshacer grupo y conservar accesos",
                    "Deshacer grupo y conservar accesos",
                    () => UngroupApps(group.Id)
                )
            );
        ShowPage(
            PageIds.GroupEditor,
            group == null ? "Nuevo grupo" : "Editar grupo",
            "NOMBRE \u00b7 COLOR \u00b7 APLICACIONES",
            body,
            initialFocus: group == null ? name : null
        );
    }
}
