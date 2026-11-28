using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>
/// Tasks, notes and session widgets. Tasks and sessions are resident features; notes are created
/// when their tile is first built.
/// </summary>
internal sealed class ProductivityModule(
    TasksFeature tasks,
    Func<NotesFeature> notes,
    SessionFeature sessions
) : IWidgetModule
{
    public void Register(WidgetRegistry registry)
    {
        registry.Add(ProductivityWidgets.Tasks, _ => tasks);
        registry.Add(ProductivityWidgets.Notes, _ => notes());
        registry.Add(ProductivityWidgets.Focus, _ => new FocusWidget(sessions));
        registry.Add(ProductivityWidgets.Timer, _ => new TimerWidget(sessions));
        registry.Add(ProductivityWidgets.Stopwatch, _ => new StopwatchWidget(sessions));
    }
}
