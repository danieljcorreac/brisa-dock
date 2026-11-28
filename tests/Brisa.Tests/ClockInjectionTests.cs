using Brisa.Core;
using Xunit;

namespace Brisa.Tests;

public sealed class ClockInjectionTests
{
    static readonly DateTimeOffset Fixed = new(2031, 2, 3, 4, 5, 6, 789, TimeSpan.Zero);

    [Fact]
    public void Backup_export_stamps_the_supplied_clock()
    {
        var json = SettingsBackup.Export(new DockSettings(), new FixedClock(Fixed));
        Assert.Equal(Fixed, SettingsBackup.Read(json).CreatedAt);
    }

    [Fact]
    public void Calendar_export_stamps_the_supplied_clock()
    {
        var start = new DateTimeOffset(2031, 2, 4, 9, 0, 0, TimeSpan.Zero);
        var events = new[] { new CalendarEvent("event", "Reunión", start, start.AddHours(1)) };
        var ics = ICalendar.Export(events, new FixedClock(Fixed));
        Assert.Contains("DTSTAMP:20310203T040506Z\r\n", ics);
    }

    [Fact]
    public void Legacy_note_migration_uses_the_supplied_clock()
    {
        var settings = new DockSettings { Note = "texto" };
        settings.Normalize(new FixedClock(Fixed));
        Assert.Equal(Fixed, Assert.Single(settings.Notes).UpdatedAt);
    }

    [Fact]
    public void Restore_recovery_file_name_uses_the_store_clock()
    {
        using var temp = new TemporaryDirectory();
        var store = new SettingsStore(temp.Path, clock: new FixedClock(Fixed));
        var current = store.Load();
        string recovery = SettingsBackup.RestoreToStore(store, current, new DockSettings());
        Assert.StartsWith(
            "antes-de-restaurar-20310203-040506789-",
            Path.GetFileName(recovery),
            StringComparison.Ordinal
        );
    }

    sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }
}
