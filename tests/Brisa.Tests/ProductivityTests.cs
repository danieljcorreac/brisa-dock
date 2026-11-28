using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ProductivityTests
{
    [Fact]
    public void Renaming_a_task_keeps_its_identity_and_reminder_state()
    {
        var taskNow = DateTimeOffset.UtcNow;
        var editableTask = new TodoItem(
            "edit-fixture",
            "Original",
            RemindAt: taskNow.AddHours(-1),
            ReminderSent: true
        );
        var renamedTask = TaskEditing.Change(
            editableTask,
            "  Renamed  ",
            editableTask.RemindAt,
            taskNow
        );
        Assert.True(
            renamedTask.Text == "Renamed"
                && renamedTask.Id == editableTask.Id
                && renamedTask.ReminderSent,
            "Renaming a task keeps its identity and does not resend an unchanged reminder"
        );
    }

    [Fact]
    public void Rescheduling_a_task_prepares_a_new_reminder()
    {
        var taskNow = DateTimeOffset.UnixEpoch;
        var editableTask = new TodoItem(
            "edit-fixture",
            "Original",
            RemindAt: taskNow.AddHours(-1),
            ReminderSent: true
        );
        var rescheduledTask = TaskEditing.Change(
            editableTask,
            "Rescheduled",
            taskNow.AddHours(1),
            taskNow
        );
        Assert.True(
            !rescheduledTask.ReminderSent && rescheduledTask.RemindAt == taskNow.AddHours(1),
            "Rescheduling a task prepares a new reminder"
        );
    }

    [Fact]
    public void Removing_a_reminder_preserves_the_task()
    {
        var taskNow = DateTimeOffset.UnixEpoch;
        var editableTask = new TodoItem(
            "edit-fixture",
            "Original",
            RemindAt: taskNow.AddHours(-1),
            ReminderSent: true
        );
        Assert.True(
            TaskEditing.Change(editableTask, "Without reminder", null, taskNow).RemindAt == null,
            "Removing a task reminder preserves the task"
        );
    }

    [Theory]
    [InlineData("Invalid reminder", -1)]
    [InlineData("   ", null)]
    public void Rejects_invalid_task_edits(string text, int? minutes)
    {
        var taskNow = DateTimeOffset.UnixEpoch;
        var editableTask = new TodoItem(
            "edit-fixture",
            "Original",
            RemindAt: taskNow.AddHours(-1),
            ReminderSent: true
        );
        Assert.Throws<ArgumentException>(() =>
            TaskEditing.Change(
                editableTask,
                text,
                minutes is int offset ? taskNow.AddMinutes(offset) : null,
                taskNow
            )
        );
    }

    [Fact]
    public void Archiving_completed_tasks_preserves_records_through_backup()
    {
        var editableTask = new TodoItem("edit-fixture", "Original");
        var archivedTasks = TaskEditing.ArchiveCompleted([
            editableTask,
            editableTask with
            {
                Id = "completed",
                Done = true,
            },
            editableTask with
            {
                Id = "archived",
                Done = true,
                Archived = true,
            },
        ]);
        Assert.True(
            !archivedTasks[0].Archived
                && archivedTasks[1].Archived
                && archivedTasks[2].Archived
                && archivedTasks.Count == 3,
            "Archiving completed tasks retains all records and leaves pending tasks active"
        );
        var taskBackup = SettingsBackup.Read(
            SettingsBackup.Export(new DockSettings { Tasks = archivedTasks })
        );
        Assert.True(
            taskBackup.Settings.Tasks.Count(t => t.Archived) == 2
                && taskBackup.Settings.Tasks.Single(t => t.Id == "completed").Done,
            "Task archives survive portable backup roundtrip with completion state intact"
        );
    }

    [Fact]
    public void Legacy_tasks_remain_active_when_the_archive_field_is_absent() =>
        Assert.True(
            JsonSerializer.Deserialize<TodoItem>(
                "{\"Id\":\"legacy\",\"Text\":\"Keep me\",\"Done\":true}"
            )
                is { Archived: false, Done: true },
            "Existing task data remains active when the archive field is absent"
        );

    static CalendarEvent ExportCalendarFixture() =>
        new(
            "4fed4740a9564171a35ea4ef779326df",
            "Reunión, equipo; \\ revisión\n" + new string('ñ', 75) + " ☀",
            DateTimeOffset.Parse("2026-11-16T09:00:00+01:00"),
            DateTimeOffset.Parse("2026-11-16T10:00:00+01:00")
        );

    const string MadridCalendarFixture =
        "BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:zone-fixture\r\nSUMMARY:Zone\r\nDTSTART;TZID=Europe/Madrid:20261116T090000\r\nDTEND;TZID=Europe/Madrid:20261116T100000\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n";

    [Fact]
    public void Icalendar_round_trip_preserves_uid_unicode_and_start()
    {
        var icsEvent = ExportCalendarFixture();
        var icsRoundtrip = ICalendar.Parse(ICalendar.Export([icsEvent]));
        Assert.True(
            icsRoundtrip.Events.Count == 1
                && icsRoundtrip.Events[0].Id == icsEvent.Id
                && icsRoundtrip.Events[0].Title == icsEvent.Title
                && icsRoundtrip.Events[0].Start == icsEvent.Start,
            "iCalendar preserves UID, escaped Unicode text and UTC instants across export/import"
        );
    }

    [Fact]
    public void Icalendar_folds_physical_lines_to_seventy_five_octets() =>
        Assert.All(ICalendar.Export([ExportCalendarFixture()]).Split("\r\n"), line =>
            Assert.InRange(System.Text.Encoding.UTF8.GetByteCount(line), 0, 75)
        );

    [Fact]
    public void Icalendar_preserves_exclusive_local_end_date_for_all_day_events()
    {
        var calendarDate = new DateTimeOffset(DateTime.Today);
        var dayExport = ICalendar.Parse(
            ICalendar.Export([
                ExportCalendarFixture() with
                {
                    Start = calendarDate,
                    End = new DateTimeOffset(DateTime.Today.AddDays(1)),
                    AllDay = true,
                },
            ])
        );
        Assert.True(
            dayExport.Events.Single().AllDay
                && dayExport.Events[0].End.LocalDateTime.Date == DateTime.Today.AddDays(1),
            "All-day iCalendar export preserves exclusive local end date"
        );
    }

    [Fact]
    public void Icalendar_resolves_iana_zone_at_the_event_date() =>
        Assert.Equal(
            TimeSpan.FromHours(1),
            ICalendar.Parse(MadridCalendarFixture).Events.Single().Start.Offset
        );

    [Fact]
    public void Icalendar_omits_unknown_zones_and_unsupported_recurrence()
    {
        var tzIcs = MadridCalendarFixture;
        Assert.True(
            ICalendar.Parse(tzIcs.Replace("Europe/Madrid", "Unknown/Zone")).Omitted == 1
                && ICalendar
                    .Parse(tzIcs.Replace("SUMMARY:Zone", "RRULE:FREQ=SECONDLY\r\nSUMMARY:Zone"))
                    .Events.Count == 0,
            "Unknown zones and unsupported sub-day recurrence rules are omitted rather than shifted or flattened"
        );
    }

    [Fact]
    public void Weekly_recurrence_stays_one_series_with_distinct_occurrences()
    {
        var tzIcs = MadridCalendarFixture;
        var weeklyImport = ICalendar.Parse(
            tzIcs.Replace("SUMMARY:Zone", "RRULE:FREQ=WEEKLY;COUNT=3\r\nSUMMARY:Zone")
        );
        var weeklyOccurrences = CalendarSchedule.Between(
            weeklyImport.Events,
            DateTimeOffset.Parse("2026-11-15T00:00:00Z"),
            DateTimeOffset.Parse("2026-12-10T00:00:00Z")
        );
        Assert.True(
            weeklyImport.Events.Count == 1
                && weeklyImport.Events[0].RecurrenceIcs != null
                && weeklyOccurrences.Count == 3
                && weeklyOccurrences[1].Start == weeklyOccurrences[0].Start.AddDays(7),
            "Weekly recurrence remains one stored series and expands only the requested interval"
        );
        Assert.True(
            weeklyOccurrences.Select(o => o.Key).Distinct().Count() == 3,
            "Calendar reminder identity is distinct for each occurrence of a series"
        );
        Assert.True(
            CalendarSchedule
                .Between(
                    ICalendar.Parse(ICalendar.Export(weeklyImport.Events)).Events,
                    DateTimeOffset.Parse("2026-11-15T00:00:00Z"),
                    DateTimeOffset.Parse("2026-12-10T00:00:00Z")
                )
                .Count == 3,
            "Recurring series survive iCalendar export and reimport"
        );
    }

    [Fact]
    public void Recurring_imports_skip_excluded_dates()
    {
        var tzIcs = MadridCalendarFixture;
        var exceptionIcs = tzIcs.Replace(
            "SUMMARY:Zone",
            "RRULE:FREQ=WEEKLY;COUNT=3\r\nEXDATE;TZID=Europe/Madrid:20261123T090000\r\nSUMMARY:Zone"
        );
        Assert.True(
            CalendarSchedule
                .Between(
                    ICalendar.Parse(exceptionIcs).Events,
                    DateTimeOffset.Parse("2026-11-15T00:00:00Z"),
                    DateTimeOffset.Parse("2026-12-10T00:00:00Z")
                )
                .Count == 2,
            "Recurring imports honor excluded dates"
        );
    }

    [Fact]
    public void Recurring_wall_time_survives_the_daylight_saving_transition()
    {
        var tzIcs = MadridCalendarFixture;
        var dstIcs = tzIcs
            .Replace("20261116", "20261019")
            .Replace("SUMMARY:Zone", "RRULE:FREQ=WEEKLY;COUNT=3\r\nSUMMARY:Zone");
        var dstOccurrences = CalendarSchedule.Between(
            ICalendar.Parse(dstIcs).Events,
            DateTimeOffset.Parse("2026-10-18T00:00:00Z"),
            DateTimeOffset.Parse("2026-11-10T00:00:00Z")
        );
        Assert.True(
            dstOccurrences.Count == 3
                && dstOccurrences[0].Start.UtcDateTime.Hour == 7
                && dstOccurrences[1].Start.UtcDateTime.Hour == 8,
            "Recurring wall time survives the Madrid daylight-saving transition"
        );
    }

    [Fact]
    public void Monthly_recurrence_skips_nonexistent_month_days()
    {
        var icsEvent = ExportCalendarFixture();
        var monthly = CalendarSchedule.WithRule(
            icsEvent with
            {
                Start = DateTimeOffset.Parse("2026-01-31T09:00:00+01:00"),
                End = DateTimeOffset.Parse("2026-01-31T10:00:00+01:00"),
            },
            "FREQ=MONTHLY;COUNT=3"
        );
        var monthlyOccurrences = CalendarSchedule.Between(
            [monthly],
            DateTimeOffset.Parse("2026-01-01T00:00:00Z"),
            DateTimeOffset.Parse("2026-06-01T00:00:00Z")
        );
        Assert.True(
            monthlyOccurrences.Count == 3
                && monthlyOccurrences[1].Start.Month == 3
                && monthlyOccurrences[2].Start.Month == 5,
            "Monthly series omit nonexistent month days without shifting appointments"
        );
    }

    [Fact]
    public void Imported_recurrence_overrides_replace_or_cancel_the_original_occurrence()
    {
        var tzIcs = MadridCalendarFixture;
        var overrideIcs = tzIcs
            .Replace("SUMMARY:Zone", "RRULE:FREQ=WEEKLY;COUNT=3\r\nSUMMARY:Zone")
            .Replace(
                "END:VCALENDAR",
                "BEGIN:VEVENT\r\nUID:zone-fixture\r\nRECURRENCE-ID;TZID=Europe/Madrid:20261123T090000\r\nSUMMARY:Moved\r\nDTSTART;TZID=Europe/Madrid:20261123T110000\r\nDTEND;TZID=Europe/Madrid:20261123T120000\r\nEND:VEVENT\r\nEND:VCALENDAR"
            );
        var overrides = CalendarSchedule.Between(
            ICalendar.Parse(overrideIcs).Events,
            DateTimeOffset.Parse("2026-11-15T00:00:00Z"),
            DateTimeOffset.Parse("2026-12-10T00:00:00Z")
        );
        Assert.True(
            overrides.Count == 3
                && overrides.Count(o => o.Title == "Moved") == 1
                && overrides.Single(o => o.Title == "Moved").Start.UtcDateTime.Hour == 10,
            "A recurrence override replaces its original occurrence without duplicating it"
        );
        var cancelIcs = overrideIcs.Replace("SUMMARY:Moved", "STATUS:CANCELLED\r\nSUMMARY:Moved");
        Assert.True(
            CalendarSchedule
                .Between(
                    ICalendar.Parse(cancelIcs).Events,
                    DateTimeOffset.Parse("2026-11-15T00:00:00Z"),
                    DateTimeOffset.Parse("2026-12-10T00:00:00Z")
                )
                .Count == 2,
            "Cancelled recurrence overrides do not appear in the calendar"
        );
    }

    sealed class RecurringEdit
    {
        public IReadOnlyList<CalendarOccurrence> Weekly { get; }
        public CalendarOccurrence Selected { get; }
        public CalendarEvent Replacement { get; }
        public CalendarEvent EditedSeries { get; }
        public IReadOnlyList<CalendarOccurrence> EditedOccurrences { get; }
        public CalendarOccurrence Moved { get; }
        public CalendarEvent EditedTwice { get; }
        public CalendarEvent OmittedSeries { get; }

        public RecurringEdit()
        {
            var weeklyImport = ICalendar.Parse(
                MadridCalendarFixture.Replace(
                    "SUMMARY:Zone",
                    "RRULE:FREQ=WEEKLY;COUNT=3\r\nSUMMARY:Zone"
                )
            );
            Weekly = CalendarSchedule.Between(
                weeklyImport.Events,
                DateTimeOffset.Parse("2026-11-15T00:00:00Z"),
                DateTimeOffset.Parse("2026-12-10T00:00:00Z")
            );
            Selected = Weekly[1];
            Replacement = Selected.Series with
            {
                Title = "Only this appointment",
                Start = Selected.Start.AddDays(2),
                End = Selected.End.AddDays(2),
            };
            EditedSeries = CalendarSchedule.ChangeOccurrence(Selected, Replacement);
            EditedOccurrences = Within(EditedSeries);
            Moved = EditedOccurrences.Single(o => o.Title == Replacement.Title);
            EditedTwice = CalendarSchedule.ChangeOccurrence(
                Moved,
                Replacement with
                {
                    Start = Replacement.Start.AddHours(1),
                    End = Replacement.End.AddHours(1),
                }
            );
            OmittedSeries = CalendarSchedule.ChangeOccurrence(Moved, null);
        }

        public IReadOnlyList<CalendarOccurrence> Within(params CalendarEvent[] events) =>
            CalendarSchedule.Between(
                events,
                Weekly[0].Start.AddDays(-1),
                Weekly[^1].End.AddDays(4)
            );
    }

    [Fact]
    public void Editing_one_appointment_moves_only_that_occurrence()
    {
        var edit = new RecurringEdit();
        Assert.True(
            edit.EditedOccurrences.Count == 3
                && edit.EditedOccurrences.Count(o => o.Title == edit.Replacement.Title) == 1
                && edit.Moved.Start == edit.Replacement.Start
                && edit.EditedOccurrences.Count(o => o.Title == "Zone") == 2,
            "Editing one appointment moves only that occurrence and preserves the rest of the series"
        );
    }

    [Fact]
    public void Repeated_edits_replace_the_same_original_recurrence_identity()
    {
        var edit = new RecurringEdit();
        Assert.True(
            CalendarSchedule.Exceptions(edit.EditedTwice).Count == 1
                && CalendarSchedule.Exceptions(edit.EditedTwice)[0].OriginalStart
                    == edit.Selected.Start,
            "Repeated edits replace the same original recurrence identity instead of adding duplicates"
        );
    }

    [Fact]
    public void Omitting_a_moved_appointment_cancels_its_original_occurrence()
    {
        var edit = new RecurringEdit();
        Assert.True(
            edit.Within(edit.OmittedSeries).Count == 2
                && CalendarSchedule.Exceptions(edit.OmittedSeries).Single().Cancelled,
            "Omitting a moved appointment cancels its original occurrence without altering the series"
        );
    }

    [Fact]
    public void Restoring_an_omitted_appointment_recovers_its_original_date()
    {
        var edit = new RecurringEdit();
        var restoredSeries = CalendarSchedule.RestoreOccurrence(
            edit.OmittedSeries,
            edit.Selected.Start
        );
        Assert.True(
            CalendarSchedule.Exceptions(restoredSeries).Count == 0
                && edit.Within(restoredSeries)
                    .Select(o => o.Start)
                    .SequenceEqual(edit.Weekly.Select(o => o.Start)),
            "Restoring an omitted appointment recovers its original date and removes the exception"
        );
    }

    [Fact]
    public void Individual_appointment_edits_survive_icalendar_roundtrip()
    {
        var edit = new RecurringEdit();
        var editedRoundtrip = ICalendar.Parse(ICalendar.Export([edit.EditedTwice]));
        Assert.True(
            CalendarSchedule.Exceptions(editedRoundtrip.Events.Single()).Count == 1
                && CalendarSchedule
                    .Between(
                        editedRoundtrip.Events,
                        edit.Weekly[0].Start.AddDays(-1),
                        edit.Weekly[^1].End.AddDays(4)
                    )
                    .Count == 3,
            "Individual appointment edits survive iCalendar export and reimport"
        );
    }

    [Fact]
    public void Restoring_one_exception_preserves_the_master_rule_and_other_exceptions()
    {
        var edit = new RecurringEdit();
        var otherOccurrence = edit.EditedOccurrences.First(o => o.Title == "Zone") with
        {
            Series = edit.EditedSeries,
        };
        var twoExceptions = CalendarSchedule.ChangeOccurrence(otherOccurrence, null);
        var oneExceptionRestored = CalendarSchedule.RestoreOccurrence(
            twoExceptions,
            edit.Selected.Start
        );
        Assert.True(
            CalendarSchedule.Exceptions(oneExceptionRestored).Count == 1
                && CalendarSchedule.Exceptions(oneExceptionRestored).Single().Cancelled
                && edit.Within(oneExceptionRestored).Count == 2,
            "Restoring one exception preserves the master rule and all other exceptions"
        );
    }

    static CalendarEvent AllDayRecurringFixture(DateTime day) =>
        CalendarSchedule.WithRule(
            ExportCalendarFixture() with
            {
                Start = new DateTimeOffset(day),
                End = new DateTimeOffset(day.AddDays(1)),
                AllDay = true,
            },
            "FREQ=DAILY;COUNT=2"
        );

    [Fact]
    public void All_day_recurrence_keeps_exclusive_local_midnight_boundaries()
    {
        var day = new DateTime(2026, 11, 17);
        Assert.Single(
            CalendarSchedule.Between(
                [AllDayRecurringFixture(day)],
                new DateTimeOffset(day.AddDays(1)),
                new DateTimeOffset(day.AddDays(2))
            )
        );
    }

    [Fact]
    public void Damaged_stored_recurrence_produces_no_occurrences()
    {
        var day = new DateTime(2026, 11, 17);
        var invalidSeries = AllDayRecurringFixture(day) with
        {
            RecurrenceIcs =
                "BEGIN:VCALENDAR\r\nVERSION:2.0\r\nBEGIN:VEVENT\r\nUID:bad\r\nDTSTART;TZID=Invalid/Zone:20261117T090000\r\nRRULE:FREQ=DAILY\r\nEND:VEVENT\r\nEND:VCALENDAR",
        };
        Assert.Empty(
            CalendarSchedule.Between(
                [invalidSeries],
                new DateTimeOffset(day),
                new DateTimeOffset(day.AddDays(1))
            )
        );
    }

    [Fact]
    public void Omitting_an_all_day_occurrence_uses_its_original_date()
    {
        var day = new DateTime(2026, 11, 17);
        var calendarDate = new DateTimeOffset(day);
        var recurringDay = AllDayRecurringFixture(day);
        var dayOccurrence = CalendarSchedule
            .Between([recurringDay], calendarDate.AddDays(-1), calendarDate.AddDays(3))
            .First();
        var omittedDay = CalendarSchedule.ChangeOccurrence(dayOccurrence, null);
        Assert.True(
            CalendarSchedule
                .Between([omittedDay], calendarDate.AddDays(-1), calendarDate.AddDays(3))
                .Count == 1
                && CalendarSchedule.Exceptions(omittedDay).Single().OriginalStart
                    == dayOccurrence.Start,
            "All-day appointment omission uses the original date rather than a UTC-shifted day"
        );
    }

    [Fact]
    public void Reimport_preserves_archive_and_reminder_preferences()
    {
        var source = ICalendar.Parse(ICalendar.Export([ExportCalendarFixture()])).Events;
        var mergedEvents = new List<CalendarEvent>
        {
            source[0] with
            {
                Archived = true,
                Reminder = true,
                ReminderSent = true,
            },
        };
        var merged = ICalendar.Merge(mergedEvents, source);
        Assert.True(
            merged.Added == 0
                && merged.Updated == 1
                && mergedEvents.Count == 1
                && mergedEvents[0].Archived
                && mergedEvents[0].Reminder
                && mergedEvents[0].ReminderSent,
            "Repeated calendar imports update by UID while preserving archive and reminder preferences"
        );
    }

    [Fact]
    public void Rejects_truncated_icalendar_input() =>
        Assert.Throws<InvalidDataException>(() =>
            ICalendar.Parse("BEGIN:VCALENDAR\r\nBEGIN:VEVENT")
        );

    [Fact]
    public void Capacity_rejection_keeps_the_existing_events()
    {
        var icsEvent = ExportCalendarFixture();
        var fullCalendar = Enumerable
            .Range(0, 1000)
            .Select(i => icsEvent with { Id = "existing-" + i })
            .ToList();
        Assert.Throws<InvalidDataException>(() => ICalendar.Merge(fullCalendar, [icsEvent]));
        Assert.Equal(1000, fullCalendar.Count);
    }

    [Fact]
    public void Focus_work_completion_pauses_for_a_short_break()
    {
        var focusTest = new FocusSession(new(1, 1, 2, 2));
        var focusTime = DateTimeOffset.FromUnixTimeSeconds(2000);
        focusTest.Toggle(focusTime);
        Assert.True(
            focusTest.Tick(focusTime.AddSeconds(60))
                && focusTest.Phase == FocusPhase.ShortBreak
                && focusTest.Completed == 1
                && !focusTest.Running,
            "Focus work completion enters a paused short break"
        );
    }

    [Fact]
    public void Focus_starts_a_long_break_after_the_configured_rounds()
    {
        var focusTest = new FocusSession(new(1, 1, 2, 2));
        var focusTime = DateTimeOffset.FromUnixTimeSeconds(2000);
        focusTest.Toggle(focusTime);
        focusTest.Tick(focusTime.AddSeconds(60));
        focusTest.Toggle(focusTime.AddSeconds(60));
        focusTest.Tick(focusTime.AddSeconds(120));
        focusTest.Toggle(focusTime.AddSeconds(120));
        focusTest.Tick(focusTime.AddSeconds(180));
        Assert.True(
            focusTest.Phase == FocusPhase.LongBreak
                && focusTest.Completed == 2
                && focusTest.Remaining(focusTime.AddSeconds(180)).TotalMinutes == 2,
            "Focus long break follows configured completed rounds"
        );
    }

    [Fact]
    public void Automatic_focus_starts_the_next_phase_exactly_once()
    {
        var focusTime = DateTimeOffset.FromUnixTimeSeconds(2000);
        var automaticFocus = new FocusSession(new(1, 1, 2, 2, true));
        automaticFocus.Toggle(focusTime);
        automaticFocus.Tick(focusTime.AddSeconds(60));
        Assert.True(
            automaticFocus.Running && !automaticFocus.Tick(focusTime.AddSeconds(60)),
            "Automatic focus transition starts next phase exactly once"
        );
    }

    [Fact]
    public void Focus_checkpoint_restores_paused_without_counting_closed_time()
    {
        var focusTime = DateTimeOffset.FromUnixTimeSeconds(2000);
        var automaticFocus = new FocusSession(new(1, 1, 2, 2, true));
        automaticFocus.Toggle(focusTime);
        automaticFocus.Tick(focusTime.AddSeconds(60));
        var resumedFocus = new FocusSession(automaticFocus.Options);
        resumedFocus.Restore(automaticFocus.Snapshot(focusTime.AddSeconds(70)));
        Assert.True(
            !resumedFocus.Running
                && resumedFocus.Phase == FocusPhase.ShortBreak
                && resumedFocus.Remaining(focusTime.AddHours(3)).TotalSeconds == 50,
            "Focus checkpoint restores paused without counting app-closed time"
        );
    }

    [Theory]
    [InlineData(23, 0, true, true)]
    [InlineData(7, 59, true, true)]
    [InlineData(8, 0, true, false)]
    [InlineData(23, 0, false, false)]
    public void Quiet_hours_handle_overnight_boundaries(
        int hour,
        int minute,
        bool enabled,
        bool expected
    ) =>
        Assert.Equal(
            expected,
            AlertPolicy.IsQuiet(new(2026, 11, 15, hour, minute, 0), enabled, 22, 8)
        );

    [Fact]
    public void Legacy_note_migrates_once_without_duplication()
    {
        var migratedNotes = new DockSettings { Note = "My existing note" };
        migratedNotes.Normalize();
        migratedNotes.Normalize();
        Assert.True(
            migratedNotes.Notes.Count == 1 && migratedNotes.Notes[0].Text == "My existing note",
            "Legacy note migrates once without duplication or text loss"
        );
    }

    [Fact]
    public void Archived_notes_do_not_recreate_legacy_copies()
    {
        var archivedNotes = new DockSettings
        {
            Notes = [new("one", "Keep me", DateTimeOffset.FromUnixTimeSeconds(2000), true)],
            Note = "old",
        };
        archivedNotes.Normalize();
        Assert.True(
            archivedNotes.Notes.Count == 1
                && archivedNotes.Notes[0].Archived
                && archivedNotes.Notes[0].Text == "Keep me",
            "Archived notes retain content and do not recreate legacy copies"
        );
    }

    [Fact]
    public void Note_normalization_preserves_mixed_line_endings() =>
        Assert.True(
            NoteText.Normalize("First\rSecond\r\nThird\nFourth") == "First\nSecond\nThird\nFourth",
            "Notes preserve every line across Windows CR and CRLF representations"
        );

    [Fact]
    public void Note_titles_use_the_first_nonempty_line_and_fit_controls() =>
        Assert.True(
            NoteText.Title("\r\nFirst line\rSecond line") == "First line"
                && NoteText.Title(new string('a', 100)).Length == 60,
            "Note titles use first nonempty line and fit collection controls"
        );

    [Fact]
    public void Runs_countdown_checkpoints()
    {
        var countdown = new Countdown();
        var start = DateTimeOffset.FromUnixTimeSeconds(1000);
        countdown.Set(TimeSpan.FromSeconds(10));
        countdown.Start(start);
        countdown.Pause(start.AddSeconds(3));
        Assert.True(
            countdown.Remaining(start.AddHours(1)).TotalSeconds == 7 && !countdown.Running,
            "Timer pause freezes remaining duration"
        );
        countdown.Start(start.AddHours(1));
        Assert.True(
            countdown.CompleteIfDue(start.AddHours(1).AddSeconds(8))
                && countdown.Remaining(start.AddHours(2)) == TimeSpan.Zero
                && !countdown.CompleteIfDue(start.AddHours(3)),
            "Timer completes once after deadline"
        );
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-500, 0)]
    [InlineData(1, 1000)]
    [InlineData(400, 1000)]
    [InlineData(999, 1000)]
    [InlineData(1000, 1000)]
    [InlineData(299_001, 300_000)]
    public void Countdown_display_rounds_up_to_whole_seconds(int remainingMs, int shownMs) =>
        Assert.Equal(
            TimeSpan.FromMilliseconds(shownMs),
            Countdown.Displayed(TimeSpan.FromMilliseconds(remainingMs))
        );

    [Fact]
    public void Countdown_display_reaches_zero_only_when_due()
    {
        var countdown = new Countdown();
        var start = DateTimeOffset.FromUnixTimeSeconds(1000);
        countdown.Set(TimeSpan.FromSeconds(3));
        countdown.Start(start);
        var almost = start.AddMilliseconds(2900);
        Assert.False(countdown.CompleteIfDue(almost));
        Assert.Equal(TimeSpan.FromSeconds(1), Countdown.Displayed(countdown.Remaining(almost)));
    }
}
