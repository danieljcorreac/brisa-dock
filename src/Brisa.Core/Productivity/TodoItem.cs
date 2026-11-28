namespace Brisa.Core;

public record TodoItem(
    string Id,
    string Text,
    bool Done = false,
    DateTimeOffset? RemindAt = null,
    bool ReminderSent = false,
    bool Archived = false
);
