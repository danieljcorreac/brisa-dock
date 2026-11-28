using Brisa.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Brisa.WinUI;

internal sealed class SimpleWidget(
    IDockTiles tiles,
    WidgetDefinition definition,
    Action open,
    Func<DateTimeOffset, SimpleWidget.Face> read,
    bool glyph = false,
    Func<TimeSpan>? interval = null,
    bool meter = false,
    bool fadeDayChange = false
) : IDockWidget
{
    /// <param name="Value">Tile value text.</param>
    /// <param name="Caption">Caption under the value.</param>
    /// <param name="Description">
    /// Help text and tooltip (<see cref="TileDescription"/>); compose it so it changes at most once
    /// a minute, never with a per-second value.
    /// </param>
    /// <param name="Day">The local date the face shows, to fade the change at midnight.</param>
    public readonly record struct Face(
        string Value,
        string Caption,
        double FontSize = 18,
        double Percent = 0,
        string? Description = null,
        DateTime Day = default
    );

    TextBlock? value,
        caption;
    StackPanel? body;
    QuotaMeter? progress;
    TileDescription? description;
    Face? previous;

    public string Id => definition.Id;

    // A glyph tile's face never changes: it is written once when built and on explicit refreshes.
    public TimeSpan TickInterval =>
        interval?.Invoke() ?? (glyph ? TimeSpan.MaxValue : TimeSpan.FromSeconds(2));

    public void Deactivate() => Dispose();

    public FrameworkElement BuildTile(Action openPanel)
    {
        previous = null;
        var tile = new CaptionedTile(definition, spacedCaption: definition.Id == WidgetIds.Clock);
        value = tile.Value;
        caption = tile.Caption;
        body = tile.Body;
        tile.Face.Children.Add(glyph ? Ui.Glyph(definition.Glyph, 23) : value);
        if (meter)
            progress = tile.AddProgress(definition.Width - 24, Ink);
        var button = tiles.Tile(tile.Body, definition.Name, openPanel, definition.Width);
        description = new TileDescription(button);
        return button;
    }

    static string Ink => Ui.MetricAccent;

    public void Tick(DateTimeOffset now)
    {
        if (value == null || caption == null)
            return;
        var next = read(now);
        if (previous == next)
            return;
        if (!glyph)
        {
            if (previous?.Value != next.Value)
                value.Text = next.Value;
            // Long values (progress "100,0 %", 12-hour clocks with seconds) shrink to fit the tile.
            double size = TileTextFit.FontSize(next.Value, next.FontSize);
            if (value.FontSize != size)
                value.FontSize = size;
        }
        if (previous?.Caption != next.Caption)
            caption.Text = next.Caption;
        // Percent is already rounded to what the value shows: identical text, no motion.
        if (previous?.Percent != next.Percent)
            progress?.Set(next.Percent, Ink);
        if (next.Description != null)
            description?.Set(next.Description);
        // A new day (midnight) fades the face in once; clock ticks never animate.
        if (
            fadeDayChange
            && body != null
            && previous is { } before
            && before.Day != default
            && before.Day != next.Day
        )
            Ui.Crossfade(body, 150);
        previous = next;
    }

    public void OpenPanel() => open();

    public void Dispose()
    {
        value = null;
        caption = null;
        body = null;
        progress = null;
        description = null;
    }

    const string OpensCalendar = "Abre el calendario.";

    static string Capitalized(string text) =>
        text.Length == 0 ? text : char.ToUpper(text[0], Ui.Spanish) + text[1..];

    public static Face Clock(DockSettings settings, DateTimeOffset now) =>
        new(
            TimeText(settings, now),
            now.ToString("ddd d MMM", Ui.Spanish).ToUpperInvariant(),
            settings.Clock12Hour && settings.ClockSeconds ? 13 : 16,
            Description: ClockFormat.Time(now, settings.Clock12Hour, seconds: false)
                + ", "
                + now.ToString("dddd d 'de' MMMM", Ui.Spanish)
                + ". "
                + OpensCalendar,
            Day: now.Date
        );

    static string TimeText(DockSettings settings, DateTimeOffset now) =>
        ClockFormat.Time(now, settings.Clock12Hour, settings.ClockSeconds);

    public static Face Date(DateTimeOffset now) =>
        new(
            now.ToString("d MMM yyyy", Ui.Spanish),
            now.ToString("dddd", Ui.Spanish).ToUpperInvariant(),
            13,
            Description: Capitalized(now.ToString("dddd, d 'de' MMMM 'de' yyyy", Ui.Spanish))
                + ". "
                + OpensCalendar,
            Day: now.Date
        );

    public static Face DayNumber(DateTimeOffset now) =>
        new(
            now.Day.ToString(Ui.Spanish),
            now.ToString("MMM", Ui.Spanish).ToUpperInvariant(),
            24,
            Description: Capitalized(now.ToString("dddd, d 'de' MMMM", Ui.Spanish))
                + ". "
                + OpensCalendar,
            Day: now.Date
        );

    /// <summary>
    /// World time: the time there, the place and "MAÑANA"/"AYER" when its date differs, with the
    /// UTC offset and the difference from local time in the description.
    /// </summary>
    public static Face WorldTime(
        DockSettings settings,
        DateTimeOffset local,
        DateTimeOffset world,
        TimeZoneInfo? zone
    )
    {
        double size = settings.ClockSeconds ? 13 : 16;
        if (zone == null)
            return new("—", "SIN ZONA", size, Description: "Zona no disponible. Elige otra.");
        string place = PlaceName(zone);
        int days = WorldClock.DayOffset(world, local);
        string? marker = days switch
        {
            0 => null,
            1 => "MAÑANA",
            -1 => "AYER",
            _ => (days > 0 ? "+" : "−") + Math.Abs(days) + " D",
        };
        string upper = place.ToUpper(Ui.Spanish);
        // The caption fits about 16 characters; a long place gives way to the day marker.
        string caption =
            marker == null ? upper
            : upper.Length + 3 + marker.Length <= 16 ? upper + " · " + marker
            : marker;
        string day = days switch
        {
            1 => " (mañana)",
            -1 => " (ayer)",
            _ => "",
        };
        return new(
            TimeText(settings, world),
            caption,
            size,
            Description: $"{place}: {ClockFormat.Time(world, settings.Clock12Hour, seconds: false)}, {world.ToString("dddd d 'de' MMMM", Ui.Spanish)}{day}. {WorldClock.OffsetLabel(world.Offset)}, {Difference(world.Offset - local.Offset)}."
        );
    }

    static readonly string region = System
        .Globalization
        .RegionInfo
        .CurrentRegion
        .TwoLetterISORegionName;

    /// <summary>Short place of a zone, preferring the city of the Windows region ("Madrid").</summary>
    public static string PlaceName(TimeZoneInfo zone) => WorldClock.Place(zone, region);

    /// <summary>"8 h más que tu hora", "5,5 h menos que tu hora" or "misma hora que la tuya".</summary>
    public static string Difference(TimeSpan difference) =>
        difference == TimeSpan.Zero
            ? "misma hora que la tuya"
            : Math.Abs(difference.TotalHours).ToString("0.##", Ui.Spanish)
                + (difference > TimeSpan.Zero ? " h más que tu hora" : " h menos que tu hora");

    /// <summary>
    /// Day, month or year progress: the percentage at the precision shown (no decimals for the
    /// year), the time left as a caption and both in the description.
    /// </summary>
    public static Face Progress(ProgressPeriod period, DateTime now)
    {
        double shown = CalendarProgress.Displayed(period, now);
        string percent =
            shown.ToString(CalendarProgress.Decimals(period) == 0 ? "0" : "0.0", Ui.Spanish) + " %";
        var remaining = CalendarProgress.Remaining(period, now);
        var (amount, unit) = CalendarProgress.Coarse(remaining);
        string units = unit switch
        {
            ProgressUnit.Day => "D",
            ProgressUnit.Hour => "H",
            _ => "MIN",
        };
        string subject = period switch
        {
            ProgressPeriod.Day => "Día",
            ProgressPeriod.Month => "Mes",
            _ => "Año",
        };
        return new(
            percent,
            (amount == 1 ? "QUEDA " : "QUEDAN ") + amount + " " + units,
            Percent: shown,
            Description: $"{subject} completado al {percent}, faltan {RemainingText(remaining)}."
        );
    }

    /// <summary>"5 h 12 min", "34 d 6 h", "12 min".</summary>
    public static string RemainingText(TimeSpan remaining)
    {
        if (remaining >= TimeSpan.FromDays(1))
            return remaining.Hours == 0
                ? $"{remaining.Days} d"
                : $"{(int)remaining.TotalDays} d {remaining.Hours} h";
        if (remaining >= TimeSpan.FromHours(1))
            return remaining.Minutes == 0
                ? $"{(int)remaining.TotalHours} h"
                : $"{(int)remaining.TotalHours} h {remaining.Minutes} min";
        return $"{(int)Math.Ceiling(Math.Max(0, remaining.TotalMinutes))} min";
    }
}
