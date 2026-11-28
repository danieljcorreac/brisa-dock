namespace Brisa.Core;

/// <summary>
/// A clock that runs at the pace of another one, shifted by a fixed amount, in the other clock's
/// local time zone. Review fixtures use it to start at a chosen moment and keep ticking; timers
/// keep the inner clock's pace.
/// </summary>
public sealed class ShiftedClock(TimeProvider inner, TimeSpan shift) : TimeProvider
{
    public TimeSpan Shift => shift;

    /// <summary>A clock whose current time is <paramref name="start"/> now.</summary>
    public static ShiftedClock StartingAt(TimeProvider inner, DateTimeOffset start) =>
        new(inner, start - inner.GetUtcNow());

    public override DateTimeOffset GetUtcNow() => inner.GetUtcNow() + shift;

    public override TimeZoneInfo LocalTimeZone => inner.LocalTimeZone;

    public override long GetTimestamp() => inner.GetTimestamp();

    public override long TimestampFrequency => inner.TimestampFrequency;
}
