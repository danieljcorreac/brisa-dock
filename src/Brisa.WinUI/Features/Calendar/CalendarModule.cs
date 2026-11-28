using Brisa.Core;

namespace Brisa.WinUI;

/// <summary>
/// Clock, date and progress widgets. Local utilities are created when a tile that needs them is
/// first opened or updated.
/// </summary>
internal sealed class CalendarModule(
    IDockSettings preferences,
    IDockTiles tiles,
    CalendarFeature calendar,
    Func<LocalUtilitiesFeature> utilities
) : IWidgetModule
{
    public void Register(WidgetRegistry registry)
    {
        registry.Add(CalendarWidgets.Clock, definition => new SimpleWidget(
            tiles,
            definition,
            calendar.ShowCalendar,
            now => SimpleWidget.Clock(preferences.Settings, now),
            clock: true
        ));
        registry.Add(CalendarWidgets.DayProgress, definition =>
            Progress(definition, now => CalendarProgress.Day(now.LocalDateTime), "DEL DÍA")
        );
        registry.Add(CalendarWidgets.MonthProgress, definition =>
            Progress(definition, now => CalendarProgress.Month(now.LocalDateTime), "DEL MES")
        );
        registry.Add(CalendarWidgets.YearProgress, definition =>
            Progress(definition, now => CalendarProgress.Year(now.LocalDateTime), "DEL AÑO")
        );
        registry.Add(CalendarWidgets.Date, definition => new SimpleWidget(
            tiles,
            definition,
            calendar.ShowCalendar,
            SimpleWidget.Date
        ));
        registry.Add(CalendarWidgets.DayNumber, definition => new SimpleWidget(
            tiles,
            definition,
            calendar.ShowCalendar,
            SimpleWidget.DayNumber
        ));
        registry.Add(CalendarWidgets.WorldTime, definition => new SimpleWidget(
            tiles,
            definition,
            () => utilities().ShowWorldTime(),
            _ => SimpleWidget.WorldTime(preferences.Settings, utilities().WorldNow())
        ));
    }

    SimpleWidget Progress(
        WidgetDefinition definition,
        Func<DateTimeOffset, double> percent,
        string caption
    ) =>
        new(
            tiles,
            definition,
            () => utilities().ShowProgress(definition.Id),
            now => SimpleWidget.Progress(percent(now), caption),
            meter: true
        );
}
