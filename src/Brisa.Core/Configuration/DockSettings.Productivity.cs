namespace Brisa.Core;

public partial class DockSettings
{
    public List<TodoItem> Tasks { get; set; } = [];
    public List<CalendarEvent> Events { get; set; } = [];
    public List<string> CalendarReminderKeys { get; set; } = [];
    public FocusOptions Focus { get; set; } = new();
    public FocusCheckpoint? FocusState { get; set; }
    public double? TimerRemainingSeconds { get; set; }
    public bool QuietHours { get; set; }
    public int QuietStart { get; set; } = 22;
    public int QuietEnd { get; set; } = 8;
    public List<NoteItem> Notes { get; set; } = [];
    public string Note { get; set; } = "";
}
