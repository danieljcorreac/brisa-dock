namespace Brisa.Core;

public static class TaskEditing
{
    public static TodoItem Change(
        TodoItem item,
        string text,
        DateTimeOffset? reminder,
        DateTimeOffset now
    )
    {
        text = text.Trim();
        if (text.Length is 0 or > 300)
            throw Failure.Argument(FailureCode.TaskTextLength);
        if (reminder != item.RemindAt && reminder <= now)
            throw Failure.Argument(FailureCode.TaskReminderNotFuture);
        return item with
        {
            Text = text,
            RemindAt = reminder,
            ReminderSent = reminder == item.RemindAt && item.ReminderSent,
        };
    }

    /// <summary>
    /// The reminder an edit should store. When the user did not touch the reminder fields the
    /// stored instant is kept exactly, so a text-only edit never reschedules, resends or rejects
    /// a reminder because its offset differs from today's (daylight saving, travel).
    /// </summary>
    public static DateTimeOffset? EditedReminder(
        TodoItem item,
        bool scheduleEdited,
        DateTimeOffset? entered
    ) => scheduleEdited ? entered : item.RemindAt;

    public static TodoItem SetDone(TodoItem item, bool done) =>
        item.Done == done ? item : item with { Done = done };

    public static TodoItem Restore(TodoItem item) =>
        item.Archived ? item with { Archived = false } : item;

    /// <summary>Moves the reminder to <paramref name="until"/> and prepares a new notification.</summary>
    public static TodoItem Snooze(TodoItem item, DateTimeOffset? until) =>
        item with
        {
            RemindAt = until,
            ReminderSent = false,
        };

    /// <summary>Tomorrow at 09:00 local time, the "mañana" snooze target.</summary>
    public static DateTimeOffset TomorrowMorning(DateTimeOffset now, TimeZoneInfo zone)
    {
        var local = TimeZoneInfo.ConvertTime(now, zone);
        return LocalTimeInput.TryCombine(
            local.Date.AddDays(1),
            TimeSpan.FromHours(9),
            zone,
            out var at
        )
            ? at
            : local.AddDays(1);
    }

    /// <summary>Replaces the task with id <paramref name="id"/>; returns false when it is gone.</summary>
    public static bool Update(List<TodoItem> items, string id, Func<TodoItem, TodoItem> change)
    {
        int index = items.FindIndex(t => t.Id == id);
        if (index < 0)
            return false;
        var next = change(items[index]);
        if (next == items[index])
            return false;
        items[index] = next;
        return true;
    }

    public static List<TodoItem> ArchiveCompleted(IEnumerable<TodoItem> items) =>
        items.Select(t => t.Done && !t.Archived ? t with { Archived = true } : t).ToList();

    /// <summary>Ids that <see cref="ArchiveCompleted"/> would archive, to offer an undo.</summary>
    public static string[] CompletedIds(IEnumerable<TodoItem> items) =>
        items.Where(t => t.Done && !t.Archived).Select(t => t.Id).ToArray();

    /// <summary>Undoes an archive of the given tasks; tasks edited or removed since are skipped.</summary>
    public static int Unarchive(List<TodoItem> items, IReadOnlyCollection<string> ids)
    {
        int restored = 0;
        for (int i = 0; i < items.Count; i++)
            if (items[i].Archived && ids.Contains(items[i].Id))
            {
                items[i] = items[i] with { Archived = false };
                restored++;
            }
        return restored;
    }

    /// <summary>
    /// Removes an archived task and returns it with its position, so the deletion can be undone
    /// with <see cref="Reinsert"/>. Active tasks are never deleted directly.
    /// </summary>
    public static (TodoItem Item, int Index)? DeleteArchived(List<TodoItem> items, string id)
    {
        int index = items.FindIndex(t => t.Id == id && t.Archived);
        if (index < 0)
            return null;
        var item = items[index];
        items.RemoveAt(index);
        return (item, index);
    }

    /// <summary>Puts a deleted task back where it was (or at the end), unless its id returned.</summary>
    public static bool Reinsert(List<TodoItem> items, TodoItem item, int index)
    {
        if (items.Any(t => t.Id == item.Id))
            return false;
        items.Insert(Math.Clamp(index, 0, items.Count), item);
        return true;
    }
}

/// <summary>Turns a picked local date and time into an instant in a time zone.</summary>
public static class LocalTimeInput
{
    /// <summary>
    /// Combines the calendar date of <paramref name="date"/> with <paramref name="time"/> as wall
    /// time in <paramref name="zone"/>. Returns false for a time skipped by a daylight-saving
    /// change. An ambiguous (repeated) time resolves to its first occurrence.
    /// </summary>
    public static bool TryCombine(
        DateTime date,
        TimeSpan time,
        TimeZoneInfo zone,
        out DateTimeOffset result
    )
    {
        var local = DateTime.SpecifyKind(date.Date + time, DateTimeKind.Unspecified);
        result = default;
        if (zone.IsInvalidTime(local))
            return false;
        var offset = zone.IsAmbiguousTime(local)
            ? zone.GetAmbiguousTimeOffsets(local).Max()
            : zone.GetUtcOffset(local);
        result = new DateTimeOffset(local, offset);
        return true;
    }
}

/// <summary>What the tasks tile and its description summarise.</summary>
public sealed record TaskSummary(int Active, int Done, int Overdue, DateTimeOffset? NextReminder)
{
    public int Pending => Active - Done;

    public static TaskSummary Of(IEnumerable<TodoItem> items, DateTimeOffset now)
    {
        int active = 0,
            done = 0,
            overdue = 0;
        DateTimeOffset? next = null;
        foreach (var item in items)
        {
            if (item.Archived)
                continue;
            active++;
            if (item.Done)
            {
                done++;
                continue;
            }
            if (item.RemindAt is not { } at)
                continue;
            if (at <= now)
                overdue++;
            else if (next == null || at < next)
                next = at;
        }
        return new(active, done, overdue, next);
    }

    public static bool IsOverdue(TodoItem item, DateTimeOffset now) =>
        !item.Done && !item.Archived && item.RemindAt <= now;
}
