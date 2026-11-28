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
    // Clocks tick every second so the minute (or second) changes on time; ticks that leave the
    // text unchanged write nothing. Dates change at midnight and progress in tenths of a percent.
    static readonly TimeSpan clockCadence = TimeSpan.FromSeconds(1);
    static readonly TimeSpan dateCadence = TimeSpan.FromSeconds(15);
    static readonly TimeSpan progressCadence = TimeSpan.FromSeconds(30);

    public void Register(WidgetRegistry registry)
    {
        registry.Add(CalendarWidgets.Clock, definition => new SimpleWidget(
            tiles,
            definition,
            calendar.OpenCalendar,
            now => SimpleWidget.Clock(preferences.Settings, now),
            interval: () => clockCadence,
            fadeDayChange: true
        ));
        registry.Add(CalendarWidgets.DayProgress, definition =>
            Progress(definition, ProgressPeriod.Day)
        );
        registry.Add(CalendarWidgets.MonthProgress, definition =>
            Progress(definition, ProgressPeriod.Month)
        );
        registry.Add(CalendarWidgets.YearProgress, definition =>
            Progress(definition, ProgressPeriod.Year)
        );
        registry.Add(CalendarWidgets.Date, definition => new SimpleWidget(
            tiles,
            definition,
            calendar.OpenCalendar,
            SimpleWidget.Date,
            interval: () => dateCadence,
            fadeDayChange: true
        ));
        registry.Add(CalendarWidgets.DayNumber, definition => new SimpleWidget(
            tiles,
            definition,
            calendar.OpenCalendar,
            SimpleWidget.DayNumber,
            interval: () => dateCadence,
            fadeDayChange: true
        ));
        registry.Add(CalendarWidgets.WorldTime, definition => new SimpleWidget(
            tiles,
            definition,
            () => utilities().ShowWorldTime(),
            now =>
            {
                var (world, zone) = utilities().WorldNow(now);
                return SimpleWidget.WorldTime(preferences.Settings, now, world, zone);
            },
            interval: () => clockCadence
        ));
    }

    SimpleWidget Progress(WidgetDefinition definition, ProgressPeriod period) =>
        new(
            tiles,
            definition,
            () => utilities().ShowProgress(definition.Id),
            now => SimpleWidget.Progress(period, now.LocalDateTime),
            interval: () => progressCadence,
            meter: true
        );
}
