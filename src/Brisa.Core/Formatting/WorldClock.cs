namespace Brisa.Core;

/// <summary>
/// Labels for the world time tile and panel: a short place name for a time zone, the UTC offset
/// and how many calendar days the other place is ahead of or behind the local date.
/// </summary>
public static class WorldClock
{
    /// <summary>
    /// Calendar days from the local date to the date at the other place (+1 tomorrow there,
    /// −1 yesterday there), comparing wall-clock dates.
    /// </summary>
    public static int DayOffset(DateTimeOffset world, DateTimeOffset local) =>
        (world.DateTime.Date - local.DateTime.Date).Days;

    /// <summary>"UTC+09:00", "UTC−03:30" (true minus sign) or "UTC" for a zero offset.</summary>
    public static string OffsetLabel(TimeSpan offset) =>
        offset == TimeSpan.Zero
            ? "UTC"
            : "UTC" + (offset < TimeSpan.Zero ? "−" : "+") + offset.Duration().ToString(@"hh\:mm");

    /// <summary>
    /// A short place name: the city of the zone's IANA id when the system can map it
    /// ("Asia/Tokyo" → "Tokyo"), preferring the mapping for <paramref name="region"/> (a
    /// two-letter country code, so Spain reads "Madrid" rather than "Paris" for the same zone),
    /// otherwise the first place in its display name.
    /// </summary>
    public static string Place(TimeZoneInfo zone, string? region = null)
    {
        if (zone.Id is "UTC" or "Etc/UTC" or "Coordinated Universal Time")
            return "UTC";
        string? iana = zone.HasIanaId ? zone.Id : null;
        if (
            iana == null
            && !(
                region != null
                && TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, region, out iana)
            )
        )
            TimeZoneInfo.TryConvertWindowsIdToIanaId(zone.Id, out iana);
        if (iana != null && PlaceFromIana(iana) is { Length: > 0 } city)
            return city;
        return PlaceFromDisplayName(zone.DisplayName) is { Length: > 0 } place ? place : zone.Id;
    }

    /// <summary>"America/Argentina/Buenos_Aires" → "Buenos Aires"; "Etc/GMT+5" → "GMT+5".</summary>
    public static string PlaceFromIana(string iana)
    {
        int slash = iana.LastIndexOf('/');
        string last = slash < 0 ? iana : iana[(slash + 1)..];
        return last.Replace('_', ' ').Trim();
    }

    /// <summary>"(UTC+09:00) Osaka, Sapporo, Tokio" → "Osaka"; text without a prefix is kept.</summary>
    public static string PlaceFromDisplayName(string displayName)
    {
        string text = displayName;
        int close = text.StartsWith('(') ? text.IndexOf(')') : -1;
        if (close >= 0)
            text = text[(close + 1)..];
        int end = text.IndexOfAny([',', '(']);
        if (end >= 0)
            text = text[..end];
        return text.Trim();
    }
}
