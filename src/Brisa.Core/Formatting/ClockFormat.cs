using System.Globalization;

namespace Brisa.Core;

/// <summary>
/// Clock text shared by the clock, world time and their panels. The 24-hour form is "HH:mm";
/// the 12-hour form is "h:mm" with an explicit AM/PM suffix that does not depend on the
/// thread culture.
/// </summary>
public static class ClockFormat
{
    public static string Time(DateTimeOffset time, bool twelveHour, bool seconds)
    {
        string pattern = twelveHour
            ? (seconds ? "h:mm:ss" : "h:mm")
            : (seconds ? "HH:mm:ss" : "HH:mm");
        string text = time.ToString(pattern, CultureInfo.InvariantCulture);
        return twelveHour ? text + (time.Hour < 12 ? " AM" : " PM") : text;
    }
}
