using System.Globalization;
using Brisa.Core;
using Brisa.WinUI;
using Xunit;

namespace Brisa.Tests;

public sealed class TaskEditingTests
{
    static readonly TimeZoneInfo Madrid = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");
    static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-ES");
    static readonly DateTimeOffset Now = new(2026, 11, 28, 12, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void Combining_a_regular_local_time_uses_the_zone_offset()
    {
        Assert.True(LocalTimeInput.TryCombine(new(2026, 7, 1), new(9, 30, 0), Madrid, out var at));
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 9, 30, 0, TimeSpan.FromHours(2)), at);
    }

    [Fact]
    public void A_time_skipped_by_daylight_saving_is_rejected() =>
        Assert.False(LocalTimeInput.TryCombine(new(2026, 3, 29), new(2, 30, 0), Madrid, out _));

    [Fact]
    public void A_repeated_hour_resolves_to_its_first_occurrence()
    {
        Assert.True(
            LocalTimeInput.TryCombine(new(2026, 10, 25), new(2, 30, 0), Madrid, out var at)
        );
        Assert.Equal(TimeSpan.FromHours(2), at.Offset);
    }

    [Fact]
    public void A_past_time_combines_and_is_left_to_the_editing_rule()
    {
        Assert.True(LocalTimeInput.TryCombine(new(2020, 1, 1), new(8, 0, 0), Madrid, out var at));
        Assert.Throws<ArgumentException>(() =>
            TaskEditing.Change(new TodoItem("t", "Text"), "Text", at, Now)
        );
    }

    [Fact]
    public void Text_only_edit_keeps_a_reminder_stored_with_another_offset()
    {
        // Stored in summer time (+02:00) and already sent; edited in winter (+01:00).
        var stored = new DateTimeOffset(2026, 7, 1, 9, 0, 0, TimeSpan.FromHours(2));
        var task = new TodoItem("t", "Old", RemindAt: stored, ReminderSent: true);

        var reminder = TaskEditing.EditedReminder(task, scheduleEdited: false, entered: null);
        var edited = TaskEditing.Change(task, "New", reminder, Now);

        Assert.Equal(stored, edited.RemindAt);
        Assert.True(edited.ReminderSent);
    }

    [Fact]
    public void An_edited_schedule_uses_the_entered_reminder()
    {
        var task = new TodoItem("t", "Text", RemindAt: Now.AddHours(1));
        var entered = Now.AddHours(3);

        Assert.Equal(entered, TaskEditing.EditedReminder(task, true, entered));
    }

    [Fact]
    public void Completing_a_task_keeps_its_reminder_state()
    {
        var task = new TodoItem("t", "Text", RemindAt: Now, ReminderSent: true);

        Assert.Equal(task with { Done = true }, TaskEditing.SetDone(task, true));
    }

    [Fact]
    public void Setting_the_same_done_state_returns_the_same_task()
    {
        var task = new TodoItem("t", "Text", Done: true);

        Assert.Same(task, TaskEditing.SetDone(task, true));
    }

    [Fact]
    public void Restoring_unarchives_and_keeps_completion()
    {
        var task = new TodoItem("t", "Text", Done: true, Archived: true);

        Assert.Equal(task with { Archived = false }, TaskEditing.Restore(task));
    }

    [Fact]
    public void Snoozing_prepares_a_new_notification()
    {
        var task = new TodoItem("t", "Text", RemindAt: Now.AddHours(-1), ReminderSent: true);

        var snoozed = TaskEditing.Snooze(task, Now.AddMinutes(15));

        Assert.Equal(Now.AddMinutes(15), snoozed.RemindAt);
        Assert.False(snoozed.ReminderSent);
    }

    [Fact]
    public void Tomorrow_morning_is_nine_local_time_the_next_day() =>
        Assert.Equal(
            new DateTimeOffset(2026, 11, 29, 9, 0, 0, TimeSpan.FromHours(1)),
            TaskEditing.TomorrowMorning(Now, Madrid)
        );

    [Fact]
    public void Tomorrow_morning_follows_a_daylight_saving_change() =>
        Assert.Equal(
            new DateTimeOffset(2026, 3, 29, 9, 0, 0, TimeSpan.FromHours(2)),
            TaskEditing.TomorrowMorning(
                new DateTimeOffset(2026, 3, 28, 22, 0, 0, TimeSpan.FromHours(1)),
                Madrid
            )
        );

    [Fact]
    public void Deleting_an_archived_task_can_be_undone_in_place()
    {
        var tasks = new List<TodoItem>
        {
            new("a", "A"),
            new("b", "B", Archived: true),
            new("c", "C"),
        };

        var deleted = TaskEditing.DeleteArchived(tasks, "b");
        Assert.Equal(["a", "c"], tasks.Select(t => t.Id));

        Assert.True(TaskEditing.Reinsert(tasks, deleted!.Value.Item, deleted.Value.Index));
        Assert.Equal(["a", "b", "c"], tasks.Select(t => t.Id));
    }

    [Fact]
    public void Active_tasks_are_never_deleted_directly()
    {
        var tasks = new List<TodoItem> { new("a", "A") };

        Assert.Null(TaskEditing.DeleteArchived(tasks, "a"));
        Assert.Single(tasks);
    }

    [Fact]
    public void Reinserting_does_not_duplicate_a_returned_task()
    {
        var tasks = new List<TodoItem> { new("a", "A") };

        Assert.False(TaskEditing.Reinsert(tasks, new("a", "A"), 0));
        Assert.Single(tasks);
    }

    [Fact]
    public void Archiving_completed_tasks_can_be_undone()
    {
        var tasks = new List<TodoItem>
        {
            new("done", "A", Done: true),
            new("open", "B"),
            new("old", "C", Done: true, Archived: true),
        };
        var ids = TaskEditing.CompletedIds(tasks);
        tasks = TaskEditing.ArchiveCompleted(tasks);

        Assert.Equal(1, TaskEditing.Unarchive(tasks, ids));
        Assert.False(tasks[0].Archived);
        Assert.True(tasks[2].Archived);
    }

    [Fact]
    public void Update_reports_missing_and_unchanged_tasks()
    {
        var tasks = new List<TodoItem> { new("a", "A") };

        Assert.False(TaskEditing.Update(tasks, "missing", t => t with { Done = true }));
        Assert.False(TaskEditing.Update(tasks, "a", t => t));
        Assert.True(TaskEditing.Update(tasks, "a", t => t with { Done = true }));
    }

    [Fact]
    public void Summary_counts_active_done_overdue_and_the_next_reminder()
    {
        var summary = TaskSummary.Of(
            [
                new("a", "A", Done: true),
                new("b", "B", RemindAt: Now.AddHours(-2)),
                new("c", "C", RemindAt: Now.AddHours(3)),
                new("d", "D", RemindAt: Now.AddHours(1)),
                new("e", "E", RemindAt: Now.AddHours(-5), Done: true),
                new("f", "F", Archived: true, RemindAt: Now.AddHours(-1)),
            ],
            Now
        );

        Assert.Equal(new TaskSummary(5, 2, 1, Now.AddHours(1)), summary);
        Assert.Equal(3, summary.Pending);
    }

    [Fact]
    public void Due_reminders_are_listed_in_order()
    {
        TodoItem[] tasks =
        [
            new("a", "A", RemindAt: Now.AddMinutes(-1)),
            new("b", "B", RemindAt: Now.AddMinutes(5)),
            new("c", "C", RemindAt: Now.AddDays(-1)),
            new("d", "D", RemindAt: Now.AddDays(-1), ReminderSent: true),
        ];

        Assert.Equal([0, 2], ReminderRules.DueTasks(tasks, Now));
    }

    [Theory]
    [InlineData(-3, "Vencida · 3 min")]
    [InlineData(-150, "Vencida · 2 h")]
    [InlineData(-60 * 24 * 3, "Vencida · 3 d")]
    [InlineData(90, "Hoy · 13:30")]
    [InlineData(60 * 21, "Mañana · 09:00")]
    [InlineData(60 * 24 * 5, "3 dic · 12:00")]
    public void Task_reminders_read_naturally(int minutes, string expected) =>
        Assert.Equal(expected, CoreText.TaskReminder(Now.AddMinutes(minutes), Now, false, Spanish));

    [Fact]
    public void Task_reminders_follow_the_twelve_hour_clock() =>
        Assert.Equal(
            "Hoy · 1:30 PM",
            CoreText.TaskReminder(Now.AddMinutes(90), Now, true, Spanish)
        );

    [Fact]
    public void Task_summary_text_names_overdue_and_next_reminders() =>
        Assert.Equal(
            "1 de 3 completadas, 1 vencida, próximo aviso hoy a las 13:30",
            CoreText.TaskSummaryText(
                new TaskSummary(3, 1, 1, Now.AddMinutes(90)),
                Now,
                false,
                Spanish
            )
        );
}
