using System.Globalization;

namespace Brisa.Core;

/// <summary>Sky groups for the weather glyph; the UI maps each to a glyph and palette token.</summary>
public enum WeatherSky
{
    Clear,
    PartlyCloudy,
    Cloudy,
    Fog,
    Rain,
    Snow,
    Storm,
    Unknown,
}

public static class WeatherConditions
{
    /// <summary>Readings older than this are labelled as earlier data on the tile and panel.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromMinutes(30);

    /// <summary>Groups a WMO weather code (as returned by Open-Meteo) for the glyph.</summary>
    public static WeatherSky Sky(int code) =>
        code switch
        {
            0 => WeatherSky.Clear,
            1 or 2 => WeatherSky.PartlyCloudy,
            3 => WeatherSky.Cloudy,
            45 or 48 => WeatherSky.Fog,
            (>= 51 and <= 67) or (>= 80 and <= 82) => WeatherSky.Rain,
            (>= 71 and <= 77) or 85 or 86 => WeatherSky.Snow,
            >= 95 and <= 99 => WeatherSky.Storm,
            _ => WeatherSky.Unknown,
        };

    /// <summary>Whole degrees, rounded half away from zero; never "-0".</summary>
    public static int Degrees(double value) =>
        double.IsFinite(value) ? (int)Math.Round(value, MidpointRounding.AwayFromZero) : 0;

    public static bool IsStale(WeatherReading reading, DateTimeOffset now) =>
        now - reading.UpdatedAt > StaleAfter;
}

/// <summary>
/// A typed city search: "Ciudad, país" is sent as the city name and filtered by the remainder.
/// </summary>
public readonly record struct WeatherQuery(string Name, string Qualifier)
{
    public static WeatherQuery Parse(string text)
    {
        string value = text.Trim();
        int comma = value.IndexOf(',');
        if (comma < 0)
            return new(value, "");
        return new(value[..comma].Trim(), value[(comma + 1)..].Trim());
    }

    /// <summary>
    /// Keeps the places whose region contains the qualifier (ignoring case and accents). When
    /// nothing matches, all places are kept so a misspelt country still offers results.
    /// </summary>
    public IReadOnlyList<WeatherLocation> Filter(IReadOnlyList<WeatherLocation> places)
    {
        if (Qualifier.Length == 0)
            return places;
        var compare = CultureInfo.InvariantCulture.CompareInfo;
        const CompareOptions options = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;
        string qualifier = Qualifier;
        var matches = places
            .Where(p => compare.IndexOf(p.Region, qualifier, options) >= 0)
            .ToList();
        return matches.Count > 0 ? matches : places;
    }
}

/// <summary>
/// When the weather is fetched next: every 15 minutes after a success, and after a failure
/// again in 2 minutes, doubling up to the regular interval.
/// </summary>
public sealed class WeatherSchedule(TimeProvider clock)
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan FirstRetry = TimeSpan.FromMinutes(2);

    DateTimeOffset? lastAttempt;

    public int Failures { get; private set; }

    public TimeSpan Delay =>
        Failures == 0
            ? Interval
            : TimeSpan.FromTicks(
                Math.Min(Interval.Ticks, FirstRetry.Ticks << Math.Min(Failures - 1, 8))
            );

    public bool IsDue => lastAttempt is not { } last || clock.GetUtcNow() - last >= Delay;

    public void Started() => lastAttempt = clock.GetUtcNow();

    public void Succeeded() => Failures = 0;

    public void Failed() => Failures++;

    /// <summary>Makes the next check due now, keeping the failure count.</summary>
    public void Reset() => lastAttempt = null;

    /// <summary>For a newly chosen place: due now, with no failures counted.</summary>
    public void Restart()
    {
        lastAttempt = null;
        Failures = 0;
    }

    /// <summary>After a resume or unlock: retry now only when the last attempt failed.</summary>
    public void RetryAfterFailure()
    {
        if (Failures > 0)
            lastAttempt = null;
    }
}
