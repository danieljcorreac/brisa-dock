using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed partial class CalendarFeature
{
    DateTimeOffset lastCalendarReminderCheck;

    void AddCalendarTools(StackPanel body)
    {
        var tools = Ui.Stack(8);
        int archived = settings.Events.Count(e => e.Archived);
        if (archived > 0)
            tools.Children.Add(
                Ui.Button(
                    $"Eventos archivados ({archived})",
                    "Restaurar eventos archivados",
                    ShowArchivedEvents
                )
            );
        if (settings.Events.Any(e => !e.Archived && e.RecurrenceIcs != null))
            tools.Children.Add(
                Ui.Button(
                    "Gestionar series",
                    "Revisar cambios incluso si no quedan citas este día",
                    ShowCalendarSeries
                )
            );
        var files = new Grid { ColumnSpacing = 8 };
        files.ColumnDefinitions.Add(new());
        files.ColumnDefinitions.Add(new());
        files.Children.Add(
            Ui.ButtonAsync(
                "Importar .ics…",
                "Importar eventos de un archivo iCalendar",
                ImportCalendar
            )
        );
        var export = Ui.ButtonAsync(
            "Exportar .ics…",
            "Exportar eventos a iCalendar",
            ExportCalendar
        );
        Grid.SetColumn(export, 1);
        files.Children.Add(export);
        tools.Children.Add(files);
        tools.Children.Add(
            Ui.Text(
                "Estos eventos se guardan en tu equipo. Los avisos requieren Brisa abierta y la bandeja activa. No se sincronizan con cuentas externas.",
                11,
                Ui.MutedColor
            )
        );
        body.Children.Add(tools);
    }

    string Clock(DateTimeOffset instant, TimeZoneInfo zone) =>
        ClockFormat.Time(TimeZoneInfo.ConvertTime(instant, zone), settings.Clock12Hour, false);

    /// <summary>"09:00 – 10:00", "23:00 – 29 nov 01:00", "Todo el día · hasta el 30 de noviembre".</summary>
    string EventTime(CalendarOccurrence occurrence, TimeZoneInfo zone)
    {
        if (occurrence.Series.AllDay)
        {
            // All-day bounds are local midnights of the picked dates; the end is exclusive.
            var last = occurrence.End.DateTime.Date.AddDays(-1);
            return last > occurrence.Start.DateTime.Date
                ? "Todo el día · hasta el " + last.ToString("d 'de' MMMM", Ui.Spanish)
                : "Todo el día";
        }
        var start = TimeZoneInfo.ConvertTime(occurrence.Start, zone);
        var end = TimeZoneInfo.ConvertTime(occurrence.End, zone);
        string until = Clock(occurrence.End, zone);
        if (end.Date != start.Date)
            until = end.ToString("d MMM", Ui.Spanish) + " " + until;
        return Clock(occurrence.Start, zone) + " – " + until;
    }

    string ReminderState(CalendarOccurrence occurrence) =>
        occurrence.Series.ReminderSent || settings.CalendarReminderKeys.Contains(occurrence.Key)
            ? "Recordatorio enviado"
        : occurrence.Series.AllDay ? "Aviso el mismo día a las " + AllDayReminderAt
        : "Aviso 15 minutos antes";

    /// <summary>
    /// One event of the selected day: the card opens the editor (this occurrence for a
    /// series) and "⋯" holds the other actions.
    /// </summary>
    FrameworkElement EventCard(
        CalendarOccurrence occurrence,
        DateTimeOffset now,
        TimeZoneInfo zone,
        Action<CalendarEvent> archive,
        Action<CalendarOccurrence> skip
    )
    {
        var item = occurrence.Series;
        bool recurring = item.RecurrenceIcs != null;
        // Timed events in progress read "ahora"; all-day events are simply today's.
        bool underway = !item.AllDay && occurrence.Start <= now && now < occurrence.End;
        var content = Ui.Stack(3);
        content.Children.Add(Ui.Text(occurrence.Title, 15, bold: true));
        string when = EventTime(occurrence, zone);
        content.Children.Add(
            Ui.Text(underway ? when + " · ahora" : when, 12, underway ? Ui.Accent : Ui.MutedColor)
        );
        var notes = new List<string>();
        if (recurring)
            notes.Add("Se repite");
        if (item.Reminder)
            notes.Add(ReminderState(occurrence));
        if (notes.Count > 0)
            content.Children.Add(Ui.Text(string.Join(" · ", notes), 11, Ui.MutedColor));
        content.HorizontalAlignment = HorizontalAlignment.Stretch;
        string name =
            occurrence.Title
            + ", "
            + when
            + (underway ? ", en curso" : "")
            + (notes.Count > 0 ? ", " + string.Join(", ", notes).ToLower(Ui.Spanish) : "");
        var card = Ui.Button(content, name, () =>
        {
            if (recurring)
                ShowEventEditor(item.Id, occurrence);
            else
                ShowEventEditor(item.Id);
        });
        ToolTipService.SetToolTip(card, null);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHelpText(
            card,
            recurring ? "Editar sólo esta cita" : "Editar evento"
        );
        card.HorizontalContentAlignment = HorizontalAlignment.Stretch;
        card.Padding = new Thickness(14, 10, 46, 10);
        card.CornerRadius = new CornerRadius(14);

        var menu = new MenuFlyout();
        void Entry(string text, string glyph, Action action)
        {
            var entry = new MenuFlyoutItem { Text = text, Icon = Ui.Glyph(glyph, 14) };
            entry.Click += (_, _) => ((App)Application.Current).RunUiAction(action);
            menu.Items.Add(entry);
        }
        if (recurring)
        {
            Entry("Editar sólo esta cita", "", () => ShowEventEditor(item.Id, occurrence));
            Entry("Omitir sólo esta cita", "", () => skip(occurrence));
            Entry("Editar serie completa", "", () => ShowEventEditor(item.Id));
            Entry("Cambios de la serie", "", () => ShowOccurrenceChanges(item.Id));
            menu.Items.Add(new MenuFlyoutSeparator());
            Entry("Archivar serie completa", "", () => archive(item));
        }
        else
        {
            Entry("Editar", "", () => ShowEventEditor(item.Id));
            menu.Items.Add(new MenuFlyoutSeparator());
            Entry("Archivar", "", () => archive(item));
        }
        card.ContextFlyout = menu;
        var more = Ui.Button(
            Ui.Glyph("", 14, Ui.MutedColor),
            "Más acciones para " + occurrence.Title,
            () => { }
        );
        more.Flyout = menu;
        more.Width = 36;
        more.Height = 36;
        more.Padding = new Thickness(0);
        more.Margin = new Thickness(0, 4, 4, 0);
        more.HorizontalAlignment = HorizontalAlignment.Right;
        more.VerticalAlignment = VerticalAlignment.Top;
        more.Background = Ui.Brush(DockColors.Transparent);
        more.BorderBrush = Ui.Brush(DockColors.Transparent);
        var host = new Grid();
        host.Children.Add(card);
        host.Children.Add(more);
        return host;
    }

    public void ShowEventEditor(string? id, CalendarOccurrence? occurrence = null)
    {
        var existing = settings.Events.FirstOrDefault(e => e.Id == id);
        var body = Ui.Stack(12);
        if (occurrence != null && existing != null)
            existing = existing with
            {
                Title = occurrence.Title,
                Start = occurrence.Start,
                End = occurrence.End,
            };
        if (occurrence != null)
            body.Children.Add(
                Ui.Text(
                    "Cambiarás únicamente esta cita. La repetición y los avisos siguen los ajustes de la serie.",
                    12,
                    Ui.MutedColor
                )
            );
        var title = new TextBox
        {
            Header = "Título",
            Text = existing?.Title ?? "",
            MaxLength = 120,
        };
        body.Children.Add(title);
        // The editor works in local wall-clock time: all-day bounds are stored as local
        // midnights of the picked dates, timed ones are shown in the current time zone.
        var zone = time.LocalTimeZone;
        DateTime Wall(DateTimeOffset instant, bool wholeDay) =>
            wholeDay ? instant.DateTime : TimeZoneInfo.ConvertTime(instant, zone).DateTime;
        var startWall =
            existing == null
                ? selectedCalendarDate.Date.AddHours(9)
                : Wall(existing.Start, existing.AllDay);
        var endWall =
            existing == null ? startWall.AddHours(1) : Wall(existing.End, existing.AllDay);
        var noon = startWall.Date.AddHours(12);
        var date = new CalendarDatePicker
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Header = "Fecha",
            Date = new DateTimeOffset(noon, zone.GetUtcOffset(noon)),
            DateFormat = "{day.integer} {month.abbreviated} {year.full}",
            Language = Ui.Spanish.Name,
            FirstDayOfWeek = Windows.Globalization.DayOfWeek.Monday,
        };
        body.Children.Add(date);
        var allDay = new ToggleSwitch
        {
            Header = "Todo el día",
            IsOn = existing?.AllDay ?? false,
            IsEnabled = occurrence == null,
        };
        body.Children.Add(allDay);
        var hour = new TimePicker
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            Header = "Hora",
            Time = existing?.AllDay == true ? TimeSpan.FromHours(9) : startWall.TimeOfDay,
            ClockIdentifier = settings.Clock12Hour ? "12HourClock" : "24HourClock",
            MinuteIncrement = 1,
        };
        body.Children.Add(hour);
        var duration = new NumberBox
        {
            Header = "Duración (minutos)",
            Value = existing == null || existing.AllDay ? 60 : (endWall - startWall).TotalMinutes,
            Minimum = 5,
            Maximum = 10080,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        body.Children.Add(duration);
        void Update()
        {
            hour.IsEnabled = !allDay.IsOn;
            duration.IsEnabled = !allDay.IsOn;
            hour.Visibility = duration.Visibility = allDay.IsOn
                ? Visibility.Collapsed
                : Visibility.Visible;
        }
        allDay.Toggled += (_, _) => Update();
        Update();
        var reminder = new ToggleSwitch
        {
            IsOn = existing?.Reminder ?? false,
            IsEnabled = occurrence == null,
        };
        void UpdateReminder() => reminder.Header = ReminderRule(allDay.IsOn);
        allDay.Toggled += (_, _) => UpdateReminder();
        UpdateReminder();
        body.Children.Add(reminder);
        var repeat = new ComboBox
        {
            Header = "Repetición",
            ItemsSource = new[]
            {
                "No repetir",
                "Cada día",
                "Cada semana",
                "Cada mes",
                "Cada año",
                "Conservar regla actual",
            },
            SelectedIndex = existing?.RecurrenceIcs == null ? 0 : 5,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        body.Children.Add(repeat);
        var interval = new NumberBox
        {
            Header = "Repetir cada (intervalos)",
            Value = 1,
            Minimum = 1,
            Maximum = 365,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact,
        };
        body.Children.Add(interval);
        var repeatUntil = new CalendarDatePicker { Header = "Último día de repetición (opcional)" };
        body.Children.Add(repeatUntil);
        var repeatHelp = Ui.Text(
            "Los días que no existen, como el 31 de febrero, se omiten. Sin fecha final la serie continúa.",
            11,
            Ui.MutedColor
        );
        body.Children.Add(repeatHelp);
        void UpdateRepeat()
        {
            bool editable = occurrence == null && repeat.SelectedIndex is >= 1 and <= 4;
            interval.Visibility =
                repeatUntil.Visibility =
                repeatHelp.Visibility =
                    editable ? Visibility.Visible : Visibility.Collapsed;
        }
        repeat.SelectionChanged += (_, _) => UpdateRepeat();
        UpdateRepeat();
        if (occurrence != null)
            repeat.Visibility = Visibility.Collapsed;
        var error = Ui.Status();
        body.Children.Add(error);
        body.Children.Add(
            Ui.Button(
                "Guardar evento",
                "Guardar evento local",
                () =>
                {
                    if (
                        string.IsNullOrWhiteSpace(title.Text)
                        || !date.Date.HasValue
                        || !double.IsFinite(duration.Value)
                    )
                    {
                        error.Text = "Completa el título, la fecha y la duración.";
                        return;
                    }
                    if (existing == null && settings.Events.Count >= 1000)
                    {
                        error.Text = "Se ha alcanzado el límite de 1000 eventos locales.";
                        return;
                    }
                    var startDate =
                        date.Date.Value.Date + (allDay.IsOn ? TimeSpan.Zero : hour.Time);
                    if (
                        !LocalTimeInput.TryCombine(
                            startDate.Date,
                            startDate.TimeOfDay,
                            zone,
                            out var start
                        )
                    )
                    {
                        error.Text = "Esa hora no existe por el cambio de horario. Elige otra.";
                        return;
                    }
                    try
                    {
                        var endDate = allDay.IsOn
                            ? startDate.AddDays(
                                existing?.AllDay == true
                                    ? Math.Max(1, (endWall.Date - startWall.Date).Days)
                                    : 1
                            )
                            : startDate.AddMinutes(Math.Clamp(duration.Value, 5, 10080));
                        if (
                            !LocalTimeInput.TryCombine(
                                endDate.Date,
                                endDate.TimeOfDay,
                                zone,
                                out var end
                            )
                        )
                        {
                            error.Text =
                                "La hora final coincide con un cambio de horario. Ajusta la duración.";
                            return;
                        }
                        var item = new CalendarEvent(
                            existing?.Id ?? Guid.NewGuid().ToString("N"),
                            title.Text.Trim(),
                            start,
                            end,
                            allDay.IsOn,
                            Reminder: reminder.IsOn,
                            ExternalUid: existing?.ExternalUid
                        );
                        if (occurrence != null)
                            item = CalendarSchedule.ChangeOccurrence(occurrence, item);
                        else if (repeat.SelectedIndex == 5 && existing?.RecurrenceIcs != null)
                            item = CalendarSchedule.WithRule(
                                item with
                                {
                                    RecurrenceIcs = existing.RecurrenceIcs,
                                },
                                null,
                                true
                            );
                        else if (repeat.SelectedIndex is >= 1 and <= 4)
                        {
                            if (!double.IsFinite(interval.Value))
                            {
                                error.Text = "Elige un intervalo válido.";
                                return;
                            }
                            string frequency = repeat.SelectedIndex switch
                            {
                                1 => "DAILY",
                                2 => "WEEKLY",
                                3 => "MONTHLY",
                                _ => "YEARLY",
                            };
                            string rule =
                                $"FREQ={frequency};INTERVAL={Math.Clamp((int)interval.Value, 1, 365)}";
                            if (repeatUntil.Date is { } until)
                            {
                                if (until.Date < startDate.Date)
                                {
                                    error.Text = "La fecha final debe ser posterior al inicio.";
                                    return;
                                }
                                var last = new DateTimeOffset(until.Date.AddDays(1).AddSeconds(-1));
                                rule +=
                                    ";UNTIL="
                                    + (
                                        allDay.IsOn
                                            ? until.Date.ToString("yyyyMMdd")
                                            : last.UtcDateTime.ToString("yyyyMMdd'T'HHmmss'Z'")
                                    );
                            }
                            item = CalendarSchedule.WithRule(item, rule);
                        }
                        int at = settings.Events.FindIndex(e => e.Id == item.Id);
                        if (at < 0)
                            settings.Events.Add(item);
                        else
                            settings.Events[at] = item;
                        selectedCalendarDate = startDate.Date;
                        calendarMonth = CalendarGrid.MonthOf(startDate);
                        lastCalendarReminderCheck = DateTimeOffset.MinValue;
                        preferences.Save();
                        ShowCalendar();
                    }
                    catch (ArgumentOutOfRangeException)
                    {
                        error.Text = "La fecha o la duración están fuera del intervalo permitido.";
                    }
                    catch (Exception e)
                        when (e
                                is System.IO.InvalidDataException
                                    or FormatException
                                    or InvalidOperationException
                                    or ArgumentException
                        )
                    {
                        error.Text =
                            "No se pudo guardar la cita. Revisa los datos y el límite de cambios de la serie.";
                    }
                },
                true
            )
        );
        body.Children.Add(Ui.Button("Cancelar", "Cancelar evento", ShowCalendar));
        panels.ShowPage(
            PageIds.EventEditor,
            occurrence != null ? "Editar esta cita"
                : existing == null ? "Nuevo evento"
                : "Editar evento",
            "CALENDARIO LOCAL",
            body,
            initialFocus: title
        );
    }

    bool SaveOccurrenceChange(Func<CalendarEvent> change, bool show = true)
    {
        try
        {
            var updated = change();
            int at = settings.Events.FindIndex(e => e.Id == updated.Id);
            if (at < 0)
                return false;
            settings.Events[at] = updated;
            lastCalendarReminderCheck = DateTimeOffset.MinValue;
            preferences.Save();
            if (show)
                ShowCalendar();
            return true;
        }
        catch (Exception e)
            when (e
                    is System.IO.InvalidDataException
                        or FormatException
                        or InvalidOperationException
                        or ArgumentException
            )
        {
            panels.ShowMessage(
                "Calendario",
                "No se pudo aplicar el cambio a la serie. Los datos anteriores se conservan."
            );
            return false;
        }
    }

    public void ShowCalendarSeries()
    {
        var body = Ui.Stack(10);
        if (!settings.Events.Any(e => !e.Archived && e.RecurrenceIcs != null))
            body.Children.Add(
                Ui.Text(
                    "No tienes series recurrentes. Puedes crear una desde el calendario.",
                    13,
                    Ui.MutedColor
                )
            );
        foreach (var item in settings.Events.Where(e => !e.Archived && e.RecurrenceIcs != null))
            body.Children.Add(
                Ui.Button(item.Title, "Gestionar serie " + item.Title, () =>
                    ShowOccurrenceChanges(item.Id)
                )
            );
        body.Children.Add(Ui.Button("Volver", "Volver al calendario", ShowCalendar));
        panels.ShowPage(PageIds.CalendarSeries, "Series recurrentes", "CALENDARIO LOCAL", body);
    }

    public void ShowOccurrenceChanges(string id)
    {
        var series = settings.Events.FirstOrDefault(e => e.Id == id);
        if (series == null)
            return;
        var body = Ui.Stack(10);
        IReadOnlyList<CalendarSchedule.ExceptionInfo>? changes = null;
        try
        {
            changes = CalendarSchedule.Exceptions(series);
        }
        catch (Exception e)
            when (e
                    is ArgumentException
                        or InvalidOperationException
                        or FormatException
                        or System.IO.InvalidDataException
                        or TimeZoneNotFoundException
            )
        {
            body.Children.Add(Ui.Text("No se pueden leer los cambios de esta serie.", 13));
        }
        if (changes != null)
        {
            if (changes.Count == 0)
                body.Children.Add(Ui.Text("Esta serie no tiene citas modificadas u omitidas.", 13));
            foreach (var change in changes)
            {
                var card = Ui.Stack(6);
                card.Children.Add(Ui.Text(change.Title, 16, bold: true));
                card.Children.Add(
                    Ui.Text(
                        $"Fecha original: {change.OriginalStart.LocalDateTime:dd/MM/yyyy HH:mm} · {(change.Cancelled ? "Omitida" : "Modificada")}",
                        12,
                        Ui.MutedColor
                    )
                );
                card.Children.Add(
                    Ui.Button(
                        "Recuperar cita original",
                        "Restaurar la fecha y el contenido de la serie",
                        () =>
                            SaveOccurrenceChange(() =>
                                CalendarSchedule.RestoreOccurrence(series, change.OriginalStart)
                            )
                    )
                );
                body.Children.Add(Ui.Card(card, 12));
            }
        }
        body.Children.Add(
            Ui.Button("Editar serie completa", "Editar la serie completa", () =>
                ShowEventEditor(id)
            )
        );
        body.Children.Add(Ui.Button("Volver", "Volver al calendario", ShowCalendar));
        panels.ShowPage(PageIds.CalendarExceptions, series.Title, "CAMBIOS INDIVIDUALES", body);
    }

    public void ShowArchivedEvents()
    {
        var body = Ui.Stack(10);
        if (!settings.Events.Any(e => e.Archived))
            body.Children.Add(Ui.Text("No tienes eventos archivados.", 13, Ui.MutedColor));
        foreach (var item in settings.Events.Where(e => e.Archived).OrderByDescending(e => e.Start))
            body.Children.Add(
                Ui.Button(item.Title + " · Restaurar", "Restaurar evento " + item.Title, () =>
                {
                    settings.Events[settings.Events.FindIndex(e => e.Id == item.Id)] = item with
                    {
                        Archived = false,
                    };
                    preferences.Save();
                    ShowArchivedEvents();
                })
            );
        body.Children.Add(Ui.Button("Volver al calendario", "Volver al calendario", ShowCalendar));
        panels.ShowPage(PageIds.EventArchive, "Eventos archivados", "RECUPERAR EVENTOS", body);
    }

    public void RegisterPeriodicWork(PeriodicWork periodic) =>
        periodic.Register(DockTickSlot.CalendarReminders, TickCalendarReminders);

    void TickCalendarReminders()
    {
        if (notifications.QuietNow || !notifications.TrayActive)
            return;
        var now = time.GetLocalNow();
        if (now - lastCalendarReminderCheck < TimeSpan.FromSeconds(15))
            return;
        lastCalendarReminderCheck = now;
        bool changed = false;
        foreach (
            var occurrence in ReminderRules.DueCalendarOccurrences(
                settings.Events,
                settings.CalendarReminderKeys,
                now,
                time.LocalTimeZone
            )
        )
        {
            var item = occurrence.Series;
            if (!notifications.Notify("Evento próximo", ReminderMessage(occurrence, now)))
                continue;
            settings.CalendarReminderKeys.Add(occurrence.Key);
            if (item.RecurrenceIcs == null)
                settings.Events[settings.Events.FindIndex(e => e.Id == item.Id)] = item with
                {
                    ReminderSent = true,
                };
            changed = true;
        }
        if (settings.CalendarReminderKeys.Count > 2000)
            settings.CalendarReminderKeys.RemoveRange(
                0,
                settings.CalendarReminderKeys.Count - 2000
            );
        if (changed)
            preferences.Save();
    }

    string AllDayReminderAt =>
        ClockFormat.Time(
            new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero)
                + ReminderRules.AllDayReminderTime,
            settings.Clock12Hour,
            seconds: false
        );

    string ReminderRule(bool allDay) =>
        allDay ? "Recordar el mismo día a las " + AllDayReminderAt : "Recordar 15 minutos antes";

    /// <summary>"Reunión · en 15 min (14:30)", "Reunión · ahora (14:30)" or "Viaje · hoy, todo el día".</summary>
    string ReminderMessage(CalendarOccurrence occurrence, DateTimeOffset now)
    {
        if (occurrence.Series.AllDay)
            return occurrence.Title + " · hoy, todo el día";
        int minutes = ReminderRules.MinutesUntil(occurrence.Start, now);
        string at = ClockFormat.Time(
            occurrence.Start.ToOffset(now.Offset),
            settings.Clock12Hour,
            seconds: false
        );
        return occurrence.Title + (minutes == 0 ? " · ahora" : $" · en {minutes} min") + $" ({at})";
    }
}
