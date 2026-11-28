using Brisa.Core;
using Microsoft.UI.Xaml;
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
        bool changed = false;
        for (int i = 0; i < settings.Tasks.Count; i++)
        {
            var task = settings.Tasks[i];
            if (!ReminderRules.IsDue(task, now))
                continue;
            if (notifications.Notify("Tarea pendiente", task.Text))
            {
                settings.Tasks[i] = task with { ReminderSent = true };
                changed = true;
            }
        }
        if (changed)
            preferences.Save();
    }

    public void ShowTasks()
    {
        var body = Ui.Stack(10);
        int count = settings.Tasks.Count(t => !t.Archived && !t.Done),
            total = settings.Tasks.Count(t => !t.Archived);
        var summary = Ui.Text(
            total == 0 ? "Una cosa cada vez." : $"{total - count} de {total} completadas",
            13,
            Ui.MutedColor
        );
        body.Children.Add(summary);
        var taskProgress = new QuotaMeter(
            total == 0 ? 0 : 100d * (total - count) / total,
            5,
            Ui.Palette.ProductivityProgress
        );
        body.Children.Add(taskProgress);
        var createForm = Ui.Stack(8);
        var input = new TextBox
        {
            PlaceholderText = "A\u00f1adir una tarea\u2026",
            MaxLength = 300,
            CornerRadius = new CornerRadius(12),
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(input, "Nueva tarea");
        createForm.Children.Add(input);
        var remind = new CheckBox { Content = "Recordarme esta tarea" };
        createForm.Children.Add(remind);
        var initialReminder = clock.GetLocalNow().AddMinutes(15);
        var date = new CalendarDatePicker
        {
            Date = initialReminder,
            PlaceholderText = "Fecha",
            IsEnabled = false,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var time = new TimePicker
        {
            Time = initialReminder.TimeOfDay,
            ClockIdentifier = "24HourClock",
            IsEnabled = false,
        };
        var schedule = Ui.Stack(8);
        schedule.Children.Add(date);
        schedule.Children.Add(time);
        schedule.Visibility = Visibility.Collapsed;
        createForm.Children.Add(schedule);
        remind.Checked += (_, _) =>
        {
            date.IsEnabled = time.IsEnabled = true;
            schedule.Visibility = Visibility.Visible;
        };
        remind.Unchecked += (_, _) =>
        {
            date.IsEnabled = time.IsEnabled = false;
            schedule.Visibility = Visibility.Collapsed;
        };
        var error = Ui.Status(12, Ui.ValidationInk);
        createForm.Children.Add(error);
        Action? resetForm = null;
        void Add()
        {
            if (string.IsNullOrWhiteSpace(input.Text))
                return;
            DateTimeOffset? when = null;
            if (remind.IsChecked == true)
            {
                if (date.Date == null)
                {
                    error.Text = "Elige una fecha.";
                    return;
                }
                var local = DateTime.SpecifyKind(
                    date.Date.Value.Date + time.Time,
                    DateTimeKind.Unspecified
                );
                if (TimeZoneInfo.Local.IsInvalidTime(local))
                {
                    error.Text = "Esa hora no existe por el cambio de horario.";
                    return;
                }
                when = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
                if (when <= clock.GetLocalNow())
                {
                    error.Text = "El recordatorio debe ser futuro.";
                    return;
                }
            }
            settings.Tasks.Add(
                new(Guid.NewGuid().ToString("N"), input.Text.Trim(), RemindAt: when)
            );
            taskFilter = 0;
            taskSearch = "";
            preferences.Save();
            work.Refresh();
            resetForm?.Invoke();
        }
        input.KeyDown += (_, e) =>
        {
            if (e.Key == Windows.System.VirtualKey.Enter)
            {
                e.Handled = true;
                Add();
            }
        };
        createForm.Children.Add(Ui.Button("+ A\u00f1adir tarea", "A\u00f1adir tarea", Add, true));
        var creation = new Expander
        {
            Header = "+ Nueva tarea",
            Content = createForm,
            IsExpanded = total == 0,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
        };
        body.Children.Add(creation);
        var search = new TextBox
        {
            PlaceholderText = "Buscar en mis tareas",
            Text = taskSearch,
            MaxLength = 300,
        };
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(search, "Buscar tareas");
        body.Children.Add(search);
        var filter = new ComboBox
        {
            Header = "Mostrar",
            ItemsSource = new[] { "Todas", "Pendientes", "Completadas", "Archivadas" },
            SelectedIndex = taskFilter,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        body.Children.Add(filter);
        var list = Ui.Stack(8);
        body.Children.Add(list);
        TodoItem[] displayed = [];
        var rows =
            new Dictionary<
                (string? Id, int Occurrence),
                (TodoItem Item, FrameworkElement Card, CheckBox Check)
            >();
        TextBlock? empty = null;
        int displayedFilter = -1;
        TodoItem[]? lastRenderedTasks = null;
        int lastFilter = -1;
        string? lastSearch = null;
        resetForm = () =>
        {
            input.Text = "";
            remind.IsChecked = false;
            var next = clock.GetLocalNow().AddMinutes(15);
            date.Date = next;
            time.Time = next.TimeOfDay;
            error.Text = "";
            creation.IsExpanded = false;
            search.Text = "";
            filter.SelectedIndex = 0;
        };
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
            displayed = visible;
            displayedFilter = taskFilter;
            var root = body.XamlRoot;
            var focused =
                root == null ? null : FocusManager.GetFocusedElement(root) as DependencyObject;
            int focusedIndex = -1;
            CheckBox? restoreFocus = null;
            foreach (var row in rows.Values)
                for (
                    var element = focused;
                    element != null;
                    element = VisualTreeHelper.GetParent(element)
                )
                    if (ReferenceEquals(element, row.Card))
                    {
                        focusedIndex = list.Children.IndexOf(row.Card);
                        restoreFocus = ReferenceEquals(focused, row.Check) ? row.Check : null;
                        break;
                    }
            if (empty != null)
                list.Children.Remove(empty);
            var occurrences = new Dictionary<ValueTuple<string?>, int>();
            var keys = visible
                .Select(item =>
                {
                    var id = ValueTuple.Create(item.Id);
                    int occurrence = occurrences.GetValueOrDefault(id);
                    occurrences[id] = occurrence + 1;
                    return (Id: (string?)item.Id, Occurrence: occurrence);
                })
                .ToArray();
            var remaining = keys.ToHashSet();
            foreach (var id in rows.Keys.Where(id => !remaining.Contains(id)).ToArray())
            {
                list.Children.Remove(rows[id].Card);
                rows.Remove(id);
            }
            if (visible.Length == 0)
            {
                empty ??= Ui.Text("", 12, Ui.MutedColor);
                empty.Text =
                    taskFilter == 3
                        ? "No hay tareas archivadas que coincidan."
                        : "No hay tareas que coincidan con este filtro.";
                list.Children.Add(empty);
            }
            for (int index = 0; index < visible.Length; index++)
            {
                var item = visible[index];
                var key = keys[index];
                if (rows.TryGetValue(key, out var existing) && existing.Item == item)
                {
                    if (list.Children.IndexOf(existing.Card) != index)
                    {
                        list.Children.Remove(existing.Card);
                        list.Children.Insert(index, existing.Card);
                    }
                    continue;
                }
                if (existing.Card != null)
                    list.Children.Remove(existing.Card);
                var content = Ui.Stack(4);
                var label = Ui.Text(item.Text, 13, item.Done ? Ui.MutedColor : Ui.TextColor);
                label.MaxWidth = 265;
                content.Children.Add(label);
                if (item.RemindAt.HasValue)
                    content.Children.Add(
                        Ui.Text(
                            item.RemindAt.Value.ToLocalTime().ToString("d MMM HH:mm")
                                + (item.ReminderSent ? " \u00b7 aviso enviado" : ""),
                            10,
                            Ui.MutedColor
                        )
                    );
                var check = new CheckBox
                {
                    Content = content,
                    IsChecked = item.Done,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                };
                check.IsEnabled = !item.Archived;
                void Update()
                {
                    int i = settings.Tasks.FindIndex(t => t.Id == item.Id);
                    if (i >= 0)
                        settings.Tasks[i] = settings.Tasks[i] with
                        {
                            Done = check.IsChecked == true,
                        };
                    preferences.Save();
                    work.Refresh();
                }
                check.Checked += (_, _) => Update();
                check.Unchecked += (_, _) => Update();
                var menu = new MenuFlyout();
                void Reminder(string label, Func<DateTimeOffset?> at)
                {
                    var entry = new MenuFlyoutItem { Text = label };
                    entry.Click += (_, _) =>
                    {
                        int i = settings.Tasks.FindIndex(t => t.Id == item.Id);
                        if (i >= 0)
                            settings.Tasks[i] = settings.Tasks[i] with
                            {
                                RemindAt = at(),
                                ReminderSent = false,
                            };
                        preferences.Save();
                        work.Refresh();
                    };
                    menu.Items.Add(entry);
                }
                Reminder("Recordar en 15 minutos", () => clock.GetLocalNow().AddMinutes(15));
                Reminder("Recordar en una hora", () => clock.GetLocalNow().AddHours(1));
                Reminder("Quitar recordatorio", () => null);
                check.ContextFlyout = menu;
                var card = Ui.Stack(6);
                card.Children.Add(check);
                if (item.Archived)
                    card.Children.Add(Ui.Button("Restaurar tarea", "Restaurar " + item.Text, () =>
                        {
                            int i = settings.Tasks.FindIndex(t => t.Id == item.Id);
                            if (i >= 0)
                                settings.Tasks[i] = settings.Tasks[i] with { Archived = false };
                            preferences.Save();
                            work.Refresh();
                        }));
                else
                    card.Children.Add(
                        Ui.Button("Editar tarea y recordatorio", "Editar " + item.Text, () =>
                            ShowTaskEditor(item.Id)
                        )
                    );
                var container = Ui.Card(card, 10);
                list.Children.Insert(index, container);
                rows[key] = (item, container, check);
                if (restoreFocus == existing.Check && restoreFocus != null)
                    restoreFocus = check;
            }
            if (
                focusedIndex >= 0
                && !ReferenceEquals(FocusManager.GetFocusedElement(root!), focused)
            )
            {
                if (
                    focused is Control previous
                    && previous.IsLoaded
                    && previous.Focus(FocusState.Programmatic)
                )
                    return;
                if (
                    restoreFocus?.IsEnabled == true
                    && rows.Values.Any(row => row.Check == restoreFocus)
                )
                    restoreFocus.Focus(FocusState.Programmatic);
                else if (
                    visible.Length > 0
                    && rows[keys[Math.Min(focusedIndex, visible.Length - 1)]].Check
                        is { IsEnabled: true } next
                )
                    next.Focus(FocusState.Programmatic);
                else
                    filter.Focus(FocusState.Programmatic);
            }
        }
        search.TextChanged += (_, _) => RenderTasks();
        filter.SelectionChanged += (_, _) => RenderTasks();
        RenderTasks();
        var archive = Ui.Button(
            "Archivar las completadas",
            "Archivar tareas completadas conservando la posibilidad de restaurarlas",
            () =>
            {
                settings.Tasks = TaskEditing.ArchiveCompleted(settings.Tasks);
                preferences.Save();
                work.Refresh();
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
        panels.ShowLivePage(
            new(
                PageIds.Tasks,
                "Un poco de foco",
                "TAREAS \u00b7 RECORDATORIOS LOCALES",
                body,
                UpdatePage
            )
        );

        void UpdatePage()
        {
            int done = settings.Tasks.Count(t => !t.Archived && t.Done);
            int active = settings.Tasks.Count(t => !t.Archived);
            string text = active == 0 ? "Una cosa cada vez." : $"{done} de {active} completadas";
            if (summary.Text != text)
                summary.Text = text;
            taskProgress.Set(
                active == 0 ? 0 : 100d * done / active,
                Ui.Palette.ProductivityProgress
            );
            archive.Visibility = done > 0 ? Visibility.Visible : Visibility.Collapsed;
            RenderTasks();
        }
    }

    string taskSearch = "";
    int taskFilter;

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
            AcceptsReturn = true,
            TextWrapping = TextWrapping.Wrap,
        };
        body.Children.Add(text);
        var remind = new ToggleSwitch { Header = "Recordatorio", IsOn = task.RemindAt.HasValue };
        body.Children.Add(remind);
        var initial = task.RemindAt ?? clock.GetLocalNow().AddMinutes(15);
        var date = new CalendarDatePicker
        {
            Header = "Fecha",
            Date = initial,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        var time = new TimePicker
        {
            Header = "Hora",
            Time = initial.LocalDateTime.TimeOfDay,
            ClockIdentifier = "24HourClock",
        };
        var reminderFields = Ui.Stack(10);
        reminderFields.Children.Add(date);
        reminderFields.Children.Add(time);
        body.Children.Add(reminderFields);
        void Toggle()
        {
            date.IsEnabled = time.IsEnabled = remind.IsOn;
            reminderFields.Visibility = remind.IsOn ? Visibility.Visible : Visibility.Collapsed;
        }
        remind.Toggled += (_, _) => Toggle();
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
        body.Children.Add(
            Ui.Button(
                "Guardar cambios",
                "Guardar tarea y recordatorio",
                () =>
                {
                    DateTimeOffset? at = null;
                    if (remind.IsOn)
                    {
                        if (date.Date == null)
                        {
                            error.Text = "Elige una fecha para el recordatorio.";
                            return;
                        }
                        var local = DateTime.SpecifyKind(
                            date.Date.Value.Date + time.Time,
                            DateTimeKind.Unspecified
                        );
                        if (TimeZoneInfo.Local.IsInvalidTime(local))
                        {
                            error.Text = "Esa hora no existe por el cambio de horario.";
                            return;
                        }
                        at = new DateTimeOffset(local, TimeZoneInfo.Local.GetUtcOffset(local));
                    }
                    try
                    {
                        int index = settings.Tasks.FindIndex(t => t.Id == id);
                        if (index < 0)
                            return;
                        // Retain seconds when the visible date and minute were not changed.
                        if (
                            at.HasValue
                            && task.RemindAt.HasValue
                            && at.Value.LocalDateTime.Date == initial.LocalDateTime.Date
                            && (int)at.Value.TimeOfDay.TotalMinutes
                                == (int)initial.TimeOfDay.TotalMinutes
                        )
                            at = task.RemindAt;
                        settings.Tasks[index] = TaskEditing.Change(
                            settings.Tasks[index],
                            text.Text,
                            at,
                            clock.GetLocalNow()
                        );
                        preferences.Save();
                        work.Refresh();
                        ShowTasks();
                    }
                    catch (ArgumentException e)
                    {
                        error.Text = FailureText.Describe(e);
                    }
                },
                true
            )
        );
        body.Children.Add(Ui.Button("Cancelar", "Volver sin guardar", ShowTasks));
        panels.ShowPage(PageIds.TaskEditor, "Editar tarea", "TEXTO · FECHA · HORA", body);
    }

    (FrameworkElement, Action?) BuildTasksTile(Action open) =>
        BuildMetricTile(
            tiles,
            Definition(WidgetIds.Tasks),
            open,
            MetricShape.Tasks,
            (value, _, progress, _, _, _) =>
            {
                int total = settings.Tasks.Count(t => !t.Archived);
                int done = settings.Tasks.Count(t => !t.Archived && t.Done);
                value.Text = total == 0 ? "0" : $"{done}/{total}";
                progress!.Set(total == 0 ? 0 : done * 100d / total, Ui.MetricAccent);
                progress.Visibility = total == 0 ? Visibility.Collapsed : Visibility.Visible;
            }
        );
}
