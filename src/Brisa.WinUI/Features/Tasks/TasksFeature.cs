using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace Brisa.WinUI;

using static Brisa.WinUI.MetricTiles;

internal sealed class TasksFeature(
    IDockSettings preferences,
    IDockPanels panels,
    IDockNotifications notifications,
    IDockWork work,
    IDockTiles tiles,
    TimeProvider clock
) : IDockWidget, IResidentFeature
{
    DockSettings settings => preferences.Settings;
    Action? tileUpdate;
    public string Id => WidgetIds.Tasks;

    // Counts change on explicit refreshes; the scheduled tick only catches reminders falling due.
    public TimeSpan TickInterval => TimeSpan.FromSeconds(15);

    public void OpenPanel() => ShowTasks();

    public void Tick(DateTimeOffset now) => tileUpdate?.Invoke();

    public void Dispose() => tileUpdate = null;

    public void Deactivate() => Dispose();

    public FrameworkElement BuildTile(Action openPanel)
    {
        var result = BuildTasksTile(openPanel);
        tileUpdate = result.Item2;
        return result.Item1;
    }

    public void RegisterPeriodicWork(PeriodicWork periodic) =>
        periodic.Register(DockTickSlot.TaskReminders, Remind);

    void Remind()
    {
        if (notifications.QuietNow || !notifications.TrayActive)
            return;
        var now = clock.GetLocalNow();
        var due = ReminderRules.DueTasks(settings.Tasks, now);
        if (due.Length == 0)
            return;
        bool changed = false;
        void MarkSent(int index)
        {
            settings.Tasks[index] = settings.Tasks[index] with { ReminderSent = true };
            changed = true;
        }
        if (due.Length > ReminderRules.SeparateTaskReminders)
        {
            // Several reminders at once (after sleep or a restart) become one notification.
            var names = due.Take(3).Select(i => settings.Tasks[i].Text);
            if (
                notifications.Notify(
                    $"{due.Length} tareas pendientes",
                    string.Join(" · ", names) + (due.Length > 3 ? " …" : "")
                )
            )
                foreach (int index in due)
                    MarkSent(index);
        }
        else
            foreach (int index in due)
            {
                var task = settings.Tasks[index];
                string when = task.RemindAt is { } at
                    ? " ("
                        + ClockFormat.Time(
                            at.ToOffset(now.Offset),
                            settings.Clock12Hour,
                            seconds: false
                        )
                        + ")"
                    : "";
                if (notifications.Notify("Tarea pendiente", task.Text + when))
                    MarkSent(index);
            }
        if (changed)
        {
            preferences.Save();
            RefreshTasks();
        }
    }

    // Task changes appear in the tasks tile and the live tasks page only.
    void RefreshTasks()
    {
        work.RefreshWidget(WidgetIds.Tasks);
        panels.RefreshLivePage(PageIds.Tasks);
    }

    bool Change(string id, Func<TodoItem, TodoItem> change)
    {
        if (!TaskEditing.Update(settings.Tasks, id, change))
            return false;
        preferences.Save();
        RefreshTasks();
        return true;
    }

    // Undo offered in the open panel. Held in memory only: when the panel is opened again it is
    // dropped and the change simply stands, as the user asked.
    (string Text, Action Undo)? undoOffer;
    Action? showUndo;

    void OfferUndo(string text, Action undo, bool focus = false)
    {
        undoOffer = (text, undo);
        showUndo?.Invoke();
        if (focus)
            focusUndo?.Invoke();
    }

    Action? focusUndo;

    static Button IconButton(string glyph, string name, Action action)
    {
        var button = Ui.Button(Ui.Glyph(glyph, 14, Ui.MutedColor), name, action);
        button.Width = 36;
        button.Height = 36;
        button.Padding = new Thickness(0);
        button.HorizontalAlignment = HorizontalAlignment.Center;
        button.VerticalAlignment = VerticalAlignment.Center;
        button.Background = Ui.Brush("#00000000");
        button.BorderBrush = Ui.Brush("#00000000");
        return button;
    }

    TimePicker ReminderTime(TimeSpan value) =>
        new()
        {
            Time = new TimeSpan(value.Hours, value.Minutes, 0),
            ClockIdentifier = settings.Clock12Hour ? "12HourClock" : "24HourClock",
            MinuteIncrement = 1,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

    CalendarDatePicker ReminderDate(DateTimeOffset value) =>
        new()
        {
            Date = value,
            PlaceholderText = "Fecha",
            DateFormat = "{day.integer} {month.abbreviated} {year.full}",
            Language = Ui.Spanish.Name,
            FirstDayOfWeek = Windows.Globalization.DayOfWeek.Monday,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

    DateTimeOffset LocalNow => TimeZoneInfo.ConvertTime(clock.GetUtcNow(), clock.LocalTimeZone);

    public void ShowTasks()
    {
        // The editor replaces the list page; coming back rebuilds it, so restore the saved
        // scroll offset and focus the edited task by id.
        var returning = panels.IsPageVisible(PageIds.TaskEditor) ? editorReturn : null;
        editorReturn = null;
        if (returning == null && !panels.IsPageVisible(PageIds.Tasks))
            undoOffer = null;
        var body = Ui.Stack(10);
        var summary = Ui.Text("", 13, Ui.MutedColor);
        body.Children.Add(summary);
        var taskProgress = new QuotaMeter(0, 5, Ui.Palette.ProductivityProgress);
        body.Children.Add(taskProgress);

        // Search and filter sit above the list; created first because adding resets them.
        var listTools = new Grid { ColumnSpacing = 8 };
        listTools.ColumnDefinitions.Add(new());
        listTools.ColumnDefinitions.Add(new() { Width = new GridLength(136) });
        var search = new TextBox
        {
            PlaceholderText = "Buscar",
            Text = taskSearch,
            MaxLength = 300,
        };
        AutomationProperties.SetName(search, "Buscar tareas");
        listTools.Children.Add(search);
        var filter = new ComboBox
        {
            ItemsSource = new[] { "Todas", "Pendientes", "Completadas", "Archivadas" },
            SelectedIndex = taskFilter,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        AutomationProperties.SetName(filter, "Mostrar");
        Grid.SetColumn(filter, 1);
        listTools.Children.Add(filter);

        // Quick add: one line, Enter adds and keeps the box focused for the next task.
        Action? addTask = null;
        var addRow = new Grid { ColumnSpacing = 8 };
        addRow.ColumnDefinitions.Add(new());
        addRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var input = new TextBox
        {
            PlaceholderText = "Añadir una tarea…",
            MaxLength = 300,
            CornerRadius = new CornerRadius(12),
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetName(input, "Nueva tarea");
        addRow.Children.Add(input);
        var add = Ui.Button(
            Ui.Glyph("", 14, Ui.Palette.HighlightText),
            "Añadir tarea",
            () => addTask?.Invoke(),
            true
        );
        add.Width = 44;
        add.Padding = new Thickness(0, 9, 0, 9);
        add.VerticalAlignment = VerticalAlignment.Stretch;
        Grid.SetColumn(add, 1);
        addRow.Children.Add(add);
        body.Children.Add(addRow);

        var reminderForm = Ui.Stack(8);
        var remind = new CheckBox { Content = "Recordarme esta tarea" };
        reminderForm.Children.Add(remind);
        var initialReminder = LocalNow.AddMinutes(15);
        var date = ReminderDate(initialReminder);
        var time = ReminderTime(initialReminder.TimeOfDay);
        AutomationProperties.SetName(date, "Fecha del recordatorio");
        AutomationProperties.SetName(time, "Hora del recordatorio");
        // Stacked: the time picker needs the full width for its hour and minute columns.
        var schedule = Ui.Stack(8);
        schedule.Children.Add(date);
        schedule.Children.Add(time);
        reminderForm.Children.Add(schedule);
        var error = Ui.Status(12, Ui.ValidationInk);
        reminderForm.Children.Add(error);
        // Choosing a date or time means the user wants the reminder.
        date.DateChanged += (_, _) => remind.IsChecked = true;
        time.TimeChanged += (_, _) => remind.IsChecked = true;
        var reminderExpander = new Expander
        {
            Header = "Recordatorio",
            Content = reminderForm,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        body.Children.Add(reminderExpander);

        void Add()
        {
            error.Text = "";
            if (string.IsNullOrWhiteSpace(input.Text))
            {
                Ui.FocusSoon(input);
                return;
            }
            DateTimeOffset? when = null;
            if (remind.IsChecked == true)
            {
                if (date.Date is not { } day)
                {
                    error.Text = "Elige una fecha.";
                    reminderExpander.IsExpanded = true;
                    return;
                }
                if (
                    !LocalTimeInput.TryCombine(day.Date, time.Time, clock.LocalTimeZone, out var at)
                )
                {
                    error.Text = "Esa hora no existe por el cambio de horario.";
                    reminderExpander.IsExpanded = true;
                    return;
                }
                if (at <= clock.GetLocalNow())
                {
                    error.Text = "El recordatorio debe ser futuro.";
                    reminderExpander.IsExpanded = true;
                    return;
                }
                when = at;
            }
            settings.Tasks.Add(
                new(Guid.NewGuid().ToString("N"), input.Text.Trim(), RemindAt: when)
            );
            taskFilter = 0;
            taskSearch = "";
            preferences.Save();
            input.Text = "";
            remind.IsChecked = false;
            reminderExpander.IsExpanded = false;
            search.Text = "";
            filter.SelectedIndex = 0;
            RefreshTasks();
            Ui.FocusSoon(input);
        }
        addTask = Add;
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                Add();
            }
        };

        var undoRow = new Grid { ColumnSpacing = 10 };
        undoRow.ColumnDefinitions.Add(new());
        undoRow.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
        var undoText = Ui.Text("", 12, Ui.MutedColor);
        undoRow.Children.Add(undoText);
        var undoButton = Ui.Button("Deshacer", "Deshacer", () =>
        {
            var offer = undoOffer;
            undoOffer = null;
            showUndo?.Invoke();
            offer?.Undo();
            // The undo bar hides itself; continue from the quick-add box.
            Ui.FocusSoon(input);
        });
        undoButton.Padding = new Thickness(12, 6, 12, 6);
        Grid.SetColumn(undoButton, 1);
        undoRow.Children.Add(undoButton);
        var undoCard = Ui.Card(undoRow, 10);
        body.Children.Add(undoCard);
        void ShowUndo()
        {
            bool visible = undoOffer != null;
            undoCard.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
            if (undoOffer is { } offer)
            {
                undoText.Text = offer.Text;
                AutomationProperties.SetName(undoButton, "Deshacer: " + offer.Text);
                ToolTipService.SetToolTip(undoButton, null);
            }
        }
        showUndo = ShowUndo;
        focusUndo = () => Ui.FocusSoon(undoButton);
        ShowUndo();

        body.Children.Add(listTools);

        var list = Ui.Stack(6);
        body.Children.Add(list);
        TodoItem[] displayed = [];
        (string? Id, int Occurrence)[] shownKeys = [];
        var rows = new Dictionary<(string? Id, int Occurrence), TaskRow>();
        TextBlock? empty = null;
        int displayedFilter = -1;
        TodoItem[]? lastRenderedTasks = null;
        int lastFilter = -1;
        string? lastSearch = null;
        bool updatingChecks = false;
        bool firstRender = true;

        void FillContent(StackPanel content, TodoItem item, DateTimeOffset now)
        {
            content.Children.Clear();
            var label = Ui.Text(item.Text, 13, item.Done ? Ui.MutedColor : Ui.TextColor);
            if (item.Done)
                label.TextDecorations = Windows.UI.Text.TextDecorations.Strikethrough;
            content.Children.Add(label);
            if (item.RemindAt is { } at && !item.Archived)
            {
                bool overdue = TaskSummary.IsOverdue(item, now);
                content.Children.Add(
                    Ui.Text(
                        CoreText.TaskReminder(at, now, settings.Clock12Hour, Ui.Spanish),
                        11,
                        overdue ? Ui.Palette.MetricWarning : Ui.MutedColor,
                        bold: overdue
                    )
                );
            }
        }

        string RowName(TodoItem item, DateTimeOffset now) =>
            item.Text
            + (item.Done ? ", completada" : "")
            + (
                item.RemindAt is { } at && !item.Archived
                    ? ", " + CoreText.TaskReminder(at, now, settings.Clock12Hour, Ui.Spanish)
                    : ""
            );

        MenuFlyout RowMenu(TaskRow row)
        {
            var menu = new MenuFlyout();
            menu.Opening += (_, _) =>
            {
                menu.Items.Clear();
                var item = row.Item;
                void Entry(string text, string glyph, Action action)
                {
                    var entry = new MenuFlyoutItem { Text = text, Icon = Ui.Glyph(glyph, 14) };
                    entry.Click += (_, _) => action();
                    menu.Items.Add(entry);
                }
                bool scheduled = item.RemindAt.HasValue;
                Entry(scheduled ? "Posponer 15 minutos" : "Recordar en 15 minutos", "", () =>
                    Change(item.Id, t => TaskEditing.Snooze(t, clock.GetLocalNow().AddMinutes(15)))
                );
                Entry(scheduled ? "Posponer 1 hora" : "Recordar en 1 hora", "", () =>
                    Change(item.Id, t => TaskEditing.Snooze(t, clock.GetLocalNow().AddHours(1)))
                );
                Entry(
                    scheduled ? "Posponer a mañana a las 9:00" : "Recordar mañana a las 9:00",
                    "",
                    () =>
                        Change(item.Id, t =>
                            TaskEditing.Snooze(
                                t,
                                TaskEditing.TomorrowMorning(clock.GetUtcNow(), clock.LocalTimeZone)
                            )
                        )
                );
                if (scheduled)
                    Entry("Quitar recordatorio", "", () =>
                        Change(item.Id, t => TaskEditing.Snooze(t, null))
                    );
                menu.Items.Add(new MenuFlyoutSeparator());
                Entry("Archivar tarea", "", () =>
                {
                    if (Change(item.Id, t => t with { Archived = true }))
                        OfferUndo("Tarea archivada.", () => Change(item.Id, TaskEditing.Restore));
                });
            };
            return menu;
        }

        TaskRow CreateRow(TodoItem item, DateTimeOffset now)
        {
            var content = Ui.Stack(2);
            content.Opacity = item.Done ? .55 : 1;
            FillContent(content, item, now);
            var check = new CheckBox
            {
                Content = content,
                IsChecked = item.Done,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Center,
                MinWidth = 0,
            };
            check.IsEnabled = !item.Archived;
            AutomationProperties.SetName(check, RowName(item, now));
            var grid = new Grid { ColumnSpacing = 2 };
            grid.ColumnDefinitions.Add(new());
            grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new() { Width = GridLength.Auto });
            grid.Children.Add(check);
            TaskRow? row = null;
            Button primary = item.Archived ? IconButton("", "Restaurar " + item.Text, () =>
                {
                    if (row != null)
                        Change(row.Item.Id, TaskEditing.Restore);
                }) : IconButton("", "Editar " + item.Text, () =>
                {
                    if (row != null)
                        OpenEditor(row.Item.Id);
                });
            Grid.SetColumn(primary, 1);
            grid.Children.Add(primary);
            Button secondary = item.Archived ? IconButton("", "Eliminar " + item.Text, () =>
                {
                    if (row == null)
                        return;
                    var removed = TaskEditing.DeleteArchived(settings.Tasks, row.Item.Id);
                    if (removed is not { } deleted)
                        return;
                    preferences.Save();
                    RefreshTasks();
                    OfferUndo("Tarea eliminada.", () =>
                    {
                        if (TaskEditing.Reinsert(settings.Tasks, deleted.Item, deleted.Index))
                        {
                            preferences.Save();
                            RefreshTasks();
                        }
                    });
                }) : IconButton("", "Más acciones para " + item.Text, () => { });
            Grid.SetColumn(secondary, 2);
            grid.Children.Add(secondary);
            var card = Ui.Card(grid, 6);
            card.Padding = new Thickness(10, 6, 4, 6);
            row = new(item, card, check, content, primary, secondary);
            if (!item.Archived)
            {
                secondary.Flyout = RowMenu(row);
                check.ContextFlyout = RowMenu(row);
            }
            void Update()
            {
                if (updatingChecks || row == null)
                    return;
                Change(row.Item.Id, t => TaskEditing.SetDone(t, check.IsChecked == true));
            }
            check.Checked += (_, _) => Update();
            check.Unchecked += (_, _) => Update();
            return row;
        }

        void UpdateRow(TaskRow row, TodoItem item, DateTimeOffset now)
        {
            bool completed = !row.Item.Done && item.Done;
            bool reopened = row.Item.Done && !item.Done;
            FillContent(row.Content, item, now);
            if (row.Check.IsChecked != item.Done)
            {
                updatingChecks = true;
                try
                {
                    row.Check.IsChecked = item.Done;
                }
                finally
                {
                    updatingChecks = false;
                }
            }
            if (completed || reopened)
                // Completion dims the row over 120 ms; reduced motion sets it at once.
                Ui.Animate(row.Content, "Opacity", item.Done ? .55 : 1, 120);
            AutomationProperties.SetName(row.Check, RowName(item, now));
            string action = item.Archived ? "Restaurar " : "Editar ";
            AutomationProperties.SetName(row.Primary, action + item.Text);
            ToolTipService.SetToolTip(row.Primary, action + item.Text);
            string more = item.Archived ? "Eliminar " : "Más acciones para ";
            AutomationProperties.SetName(row.Secondary, more + item.Text);
            ToolTipService.SetToolTip(row.Secondary, more + item.Text);
            row.Item = item;
        }

        void RenderTasks()
        {
            taskSearch = search.Text;
            taskFilter = filter.SelectedIndex;
            if (
                lastFilter == taskFilter
                && lastSearch == taskSearch
                && lastRenderedTasks != null
                && settings.Tasks.SequenceEqual(lastRenderedTasks)
            )
                return;
            lastFilter = taskFilter;
            lastSearch = taskSearch;
            lastRenderedTasks = settings.Tasks.ToArray();
            var now = clock.GetLocalNow();
            var visible = settings
                .Tasks.Where(t =>
                    (taskFilter == 3 ? t.Archived : !t.Archived)
                    && (taskFilter != 1 || !t.Done)
                    && (taskFilter != 2 || t.Done)
                    && t.Text.Contains(taskSearch, StringComparison.CurrentCultureIgnoreCase)
                )
                .OrderBy(t => t.Done)
                .ThenBy(t => t.RemindAt ?? DateTimeOffset.MaxValue)
                .ToArray();
            if (displayedFilter == taskFilter && visible.SequenceEqual(displayed))
                return;
            bool sameView = displayedFilter == taskFilter && !firstRender;
            displayed = visible;
            displayedFilter = taskFilter;
            var root = body.XamlRoot;
            var focused =
                root == null ? null : FocusManager.GetFocusedElement(root) as DependencyObject;
            (string? Id, int Occurrence)? focusedKey = null;
            int focusedPart = 0;
            int focusedIndex = -1;
            foreach (var (rowKey, row) in rows)
                for (
                    var element = focused;
                    element != null;
                    element = VisualTreeHelper.GetParent(element)
                )
                    if (ReferenceEquals(element, row.Card))
                    {
                        focusedKey = rowKey;
                        focusedIndex = Array.IndexOf(shownKeys, rowKey);
                        focusedPart =
                            ReferenceEquals(focused, row.Primary) ? 1
                            : ReferenceEquals(focused, row.Secondary) ? 2
                            : 0;
                        break;
                    }
            var keys = TaskRows.Keys(visible);
            // Rows whose content changes beyond text and check state are rebuilt: plan them as
            // removed and inserted so the reconciliation keeps every other row mounted.
            var rebuilt = new HashSet<(string? Id, int Occurrence)>();
            for (int index = 0; index < visible.Length; index++)
                if (
                    rows.TryGetValue(keys[index], out var existing)
                    && !TaskRows.UpdatesInPlace(existing.Item, visible[index])
                )
                    rebuilt.Add(keys[index]);
            var plan = ListReconciliation.Plan(
                shownKeys.Where(key => !rebuilt.Contains(key)).ToArray(),
                keys.Where(key => !rebuilt.Contains(key)).ToArray()
            );
            if (empty != null)
                list.Children.Remove(empty);
            foreach (var key in plan.Removed.Concat(rebuilt))
            {
                list.Children.Remove(rows[key].Card);
                rows.Remove(key);
            }
            var detached = plan.Moved.ToHashSet();
            foreach (var key in detached)
                list.Children.Remove(rows[key].Card);
            var entering = new List<FrameworkElement>();
            for (int index = 0; index < visible.Length; index++)
            {
                var key = keys[index];
                if (rows.TryGetValue(key, out var row))
                {
                    if (row.Item != visible[index])
                        UpdateRow(row, visible[index], now);
                    if (detached.Contains(key))
                    {
                        list.Children.Insert(index, row.Card);
                        entering.Add(row.Card);
                    }
                    continue;
                }
                row = CreateRow(visible[index], now);
                rows[key] = row;
                list.Children.Insert(index, row.Card);
                entering.Add(row.Card);
            }
            shownKeys = keys;
            // A moved or new row slides in once; filter and search changes stay still.
            if (sameView && lastSearch == taskSearch && entering.Count <= 3)
                foreach (var card in entering)
                    Ui.Enter(card, 4);
            firstRender = false;
            if (visible.Length == 0)
            {
                empty ??= Ui.Text("", 12, Ui.MutedColor);
                // Name what is actually empty: a search, a filter, or the active list when every
                // task is archived ("Todas" shows the tasks that are not archived).
                empty.Text =
                    settings.Tasks.Count == 0 ? "Sin tareas. Escribe una arriba y pulsa Intro."
                    : taskSearch.Length > 0
                        ? (
                            taskFilter == 3
                                ? "No hay tareas archivadas que coincidan con la búsqueda."
                                : "No hay tareas que coincidan con la búsqueda."
                        )
                    : taskFilter switch
                    {
                        1 => "No hay tareas pendientes.",
                        2 => "No hay tareas completadas.",
                        3 => "No hay tareas archivadas.",
                        _ => settings.Tasks.All(t => t.Archived)
                            ? "Todas las tareas están archivadas. Puedes verlas en Archivadas."
                            : "Sin tareas.",
                    };
                list.Children.Add(empty);
            }
            if (
                focusedKey == null
                || ReferenceEquals(FocusManager.GetFocusedElement(root!), focused)
            )
                return;
            Control target = input;
            if (
                rows.TryGetValue(focusedKey.Value, out var kept)
                && (
                    focusedPart switch
                    {
                        1 => kept.Primary,
                        2 => kept.Secondary,
                        _ => (Control)kept.Check,
                    }
                )
                    is { IsEnabled: true } same
            )
                target = same;
            else if (visible.Length > 0)
            {
                var next = rows[keys[Math.Clamp(focusedIndex, 0, visible.Length - 1)]];
                target = next.Check.IsEnabled ? next.Check : next.Primary;
            }
            else
                target = filter;
            // A re-attached row is not loaded yet; focus it once it is.
            Ui.FocusSoon(target);
        }
        search.TextChanged += (_, _) => RenderTasks();
        filter.SelectionChanged += (_, _) => RenderTasks();
        RenderTasks();

        var archive = Ui.Button(
            "Archivar las completadas",
            "Archivar tareas completadas conservando la posibilidad de restaurarlas",
            () =>
            {
                var ids = TaskEditing.CompletedIds(settings.Tasks);
                if (ids.Length == 0)
                    return;
                settings.Tasks = TaskEditing.ArchiveCompleted(settings.Tasks);
                preferences.Save();
                RefreshTasks();
                OfferUndo(
                    ids.Length == 1 ? "1 tarea archivada." : $"{ids.Length} tareas archivadas.",
                    () =>
                    {
                        if (TaskEditing.Unarchive(settings.Tasks, ids) > 0)
                        {
                            preferences.Save();
                            RefreshTasks();
                        }
                    },
                    // The archive button hides itself; keep focus on the undo offer.
                    focus: true
                );
            }
        );
        body.Children.Add(archive);
        body.Children.Add(
            Ui.Text(
                "Los avisos requieren Brisa abierta y el icono de bandeja activo. Windows puede silenciarlos. Las horas silenciosas aplazan los avisos.",
                11,
                Ui.MutedColor
            )
        );
        long shownMinute = -1;
        var page = new LiveDockPage(
            PageIds.Tasks,
            "Un poco de foco",
            "TAREAS · RECORDATORIOS LOCALES",
            body,
            UpdatePage,
            Release: () => showUndo = focusUndo = null,
            InitialFocus: returning == null ? input : null
        );
        // The panel is sized when shown. When the content height settles at a new value (rows
        // added or removed, the reminder form opened or closed), show the same page again so the
        // panel height follows; the content is not rebuilt.
        LivePageLayout.FollowHeight(panels, page, body, () =>
        {
            // Showing the page again released it; reconnect the undo bar.
            showUndo = ShowUndo;
            focusUndo = () => Ui.FocusSoon(undoButton);
        });
        panels.ShowLivePage(page);
        if (returning is { } back)
            panels.RestorePageScroll(PageIds.Tasks, back.Offset, () =>
            {
                var row = rows.FirstOrDefault(pair => pair.Key.Id == back.TaskId).Value;
                if (row?.Primary.IsLoaded == true)
                    row.Primary.Focus(FocusState.Programmatic);
            });

        void UpdatePage()
        {
            var counts = TaskSummary.Of(settings.Tasks, clock.GetLocalNow());
            string text =
                counts.Active == 0
                    ? "Una cosa cada vez."
                    : $"{counts.Done} de {counts.Active} completadas"
                        + (
                            counts.Overdue == 0 ? ""
                            : counts.Overdue == 1 ? " · 1 vencida"
                            : $" · {counts.Overdue} vencidas"
                        );
            if (summary.Text != text)
                summary.Text = text;
            taskProgress.Set(
                counts.Active == 0 ? 0 : 100d * counts.Done / counts.Active,
                Ui.Palette.ProductivityProgress
            );
            var archiveVisibility = counts.Done > 0 ? Visibility.Visible : Visibility.Collapsed;
            if (archive.Visibility != archiveVisibility)
                archive.Visibility = archiveVisibility;
            RenderTasks();
            // Reminder lines ("Vencida · 2 h") age with the clock: refresh them once a minute.
            var now = clock.GetLocalNow();
            long minute = now.ToUnixTimeSeconds() / 60;
            if (minute == shownMinute)
                return;
            bool first = shownMinute < 0;
            shownMinute = minute;
            if (first)
                return;
            foreach (var row in rows.Values)
                if (row.Item.RemindAt.HasValue && !row.Item.Archived)
                {
                    FillContent(row.Content, row.Item, now);
                    AutomationProperties.SetName(row.Check, RowName(row.Item, now));
                }
        }
    }

    string taskSearch = "";
    int taskFilter;

    // Set when the editor opens from the list, so returning restores the list position and focus.
    (string TaskId, double Offset)? editorReturn;

    sealed class TaskRow(
        TodoItem item,
        FrameworkElement card,
        CheckBox check,
        StackPanel content,
        Button primary,
        Button secondary
    )
    {
        public TodoItem Item { get; set; } = item;
        public FrameworkElement Card { get; } = card;
        public CheckBox Check { get; } = check;
        public StackPanel Content { get; } = content;
        public Button Primary { get; } = primary;
        public Button Secondary { get; } = secondary;
    }

    void OpenEditor(string id)
    {
        editorReturn = (id, panels.PageScrollOffset ?? 0);
        ShowTaskEditor(id);
    }

    public void ShowTaskEditor(string id)
    {
        var task = settings.Tasks.FirstOrDefault(t => t.Id == id);
        if (task == null)
            return;
        var body = Ui.Stack(12);
        var text = new TextBox
        {
            Header = "Tarea",
            Text = task.Text,
            MaxLength = 300,
            TextWrapping = TextWrapping.Wrap,
        };
        body.Children.Add(text);
        var remind = new ToggleSwitch { Header = "Recordatorio", IsOn = task.RemindAt.HasValue };
        body.Children.Add(remind);
        // Show the stored reminder as local wall time, whatever offset it was saved with.
        var initial = TimeZoneInfo.ConvertTime(
            task.RemindAt ?? clock.GetUtcNow().AddMinutes(15),
            clock.LocalTimeZone
        );
        var date = ReminderDate(initial);
        date.Header = "Fecha";
        var time = ReminderTime(initial.TimeOfDay);
        time.Header = "Hora";
        var reminderFields = Ui.Stack(10);
        reminderFields.Children.Add(date);
        reminderFields.Children.Add(time);
        body.Children.Add(reminderFields);
        // Only a user change to the reminder fields reschedules; a text edit keeps the stored
        // instant (and its sent state) exactly.
        bool scheduleEdited = false;
        void Toggle()
        {
            date.IsEnabled = time.IsEnabled = remind.IsOn;
            reminderFields.Visibility = remind.IsOn ? Visibility.Visible : Visibility.Collapsed;
        }
        remind.Toggled += (_, _) =>
        {
            scheduleEdited = true;
            Toggle();
        };
        date.DateChanged += (_, _) => scheduleEdited = true;
        time.TimeChanged += (_, _) => scheduleEdited = true;
        Toggle();
        body.Children.Add(
            Ui.Text(
                "Al cambiar la fecha se prepara un nuevo aviso. Las tareas completadas no envían recordatorios.",
                11,
                Ui.MutedColor
            )
        );
        var error = Ui.Status(12, Ui.ValidationInk);
        body.Children.Add(error);
        void Save()
        {
            DateTimeOffset? entered = null;
            if (remind.IsOn && scheduleEdited)
            {
                if (date.Date is not { } day)
                {
                    error.Text = "Elige una fecha para el recordatorio.";
                    return;
                }
                if (
                    !LocalTimeInput.TryCombine(day.Date, time.Time, clock.LocalTimeZone, out var at)
                )
                {
                    error.Text = "Esa hora no existe por el cambio de horario.";
                    return;
                }
                entered = at;
            }
            try
            {
                int index = settings.Tasks.FindIndex(t => t.Id == id);
                if (index < 0)
                    return;
                var current = settings.Tasks[index];
                settings.Tasks[index] = TaskEditing.Change(
                    current,
                    text.Text,
                    TaskEditing.EditedReminder(current, scheduleEdited, entered),
                    clock.GetLocalNow()
                );
                preferences.Save();
                RefreshTasks();
                ShowTasks();
            }
            catch (ArgumentException e)
            {
                error.Text = FailureText.Describe(e);
            }
        }
        text.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                Save();
            }
        };
        body.Children.Add(Ui.Button("Guardar cambios", "Guardar tarea y recordatorio", Save, true));
        body.Children.Add(Ui.Button("Cancelar", "Volver sin guardar", ShowTasks));
        panels.ShowPage(
            PageIds.TaskEditor,
            "Editar tarea",
            "TEXTO · FECHA · HORA",
            body,
            initialFocus: text
        );
    }

    (FrameworkElement, Action?) BuildTasksTile(Action open)
    {
        TaskSummary? shown = null;
        return BuildMetricTile(
            tiles,
            Definition(WidgetIds.Tasks),
            open,
            MetricShape.Tasks,
            (value, caption, progress, description) =>
            {
                var now = clock.GetLocalNow();
                var counts = TaskSummary.Of(settings.Tasks, now);
                // Counts only change with tasks or when a reminder falls due: write on change.
                if (counts == shown)
                    return;
                shown = counts;
                string text = counts.Active == 0 ? "0" : $"{counts.Done}/{counts.Active}";
                if (value.Text != text)
                    value.Text = text;
                var local = counts.NextReminder?.ToOffset(now.Offset);
                string label =
                    counts.Overdue == 1 ? "1 VENCIDA"
                    : counts.Overdue > 1 ? $"{counts.Overdue} VENCIDAS"
                    : counts.Active > 0 && counts.Pending == 0 ? "AL DÍA"
                    : local is { } next && next.Date == now.Date
                        ? ClockFormat.Time(next, settings.Clock12Hour, seconds: false)
                    : "TAREAS";
                if (caption.Text != label)
                {
                    caption.Text = label;
                    caption.Foreground = Ui.TextBrush(
                        counts.Overdue > 0 ? Ui.Palette.MetricWarning : Ui.MutedColor
                    );
                }
                progress!.Set(
                    counts.Active == 0 ? 0 : counts.Done * 100d / counts.Active,
                    Ui.MetricAccent
                );
                progress.Visibility =
                    counts.Active == 0 ? Visibility.Collapsed : Visibility.Visible;
                description.Set(
                    CoreText.TaskSummaryText(counts, now, settings.Clock12Hour, Ui.Spanish)
                );
            }
        );
    }
}
