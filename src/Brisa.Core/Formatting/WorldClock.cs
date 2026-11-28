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
    /// otherwise the first place in its display name. When the display name, which Windows
    /// localizes, spells that city differently ("Tokio"), its spelling is used.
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
            return DisplaySpelling(city, zone.DisplayName) ?? city;
        return PlaceFromDisplayName(zone.DisplayName) is { Length: > 0 } place ? place : zone.Id;
    }

    /// <summary>"America/Argentina/Buenos_Aires" → "Buenos Aires"; "Etc/GMT+5" → "GMT+5".</summary>
    public static string PlaceFromIana(string iana)
    {
        int slash = iana.LastIndexOf('/');
        string last = slash < 0 ? iana : iana[(slash + 1)..];
        return last.Replace('_', ' ').Trim();
    }

    /// <summary>
    /// The place in a display name that is the same city as <paramref name="city"/> spelled the
    /// display name's way: ignoring case and accents and allowing small spelling differences
    /// ("Tokyo" in "(UTC+09:00) Osaka, Sapporo, Tokio" → "Tokio"). Null when none matches.
    /// </summary>
    public static string? DisplaySpelling(string city, string displayName)
    {
        string wanted = Fold(city);
        if (wanted.Length == 0)
            return null;
        string? best = null;
        int bestDistance = int.MaxValue;
        foreach (string place in DisplayPlaces(displayName))
        {
            string folded = Fold(place);
            int shorter = Math.Min(folded.Length, wanted.Length);
            int allowed =
                shorter >= 5 ? 2
                : shorter == 4 ? 1
                : 0;
            int distance = Distance(folded, wanted);
            if (distance <= allowed && distance < bestDistance)
            {
                best = place;
                bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary>"(UTC+01:00) Bruselas, Copenhague, Madrid, París" → the four places.</summary>
    static string[] DisplayPlaces(string displayName)
    {
        string text = displayName;
        int close = text.StartsWith('(') ? text.IndexOf(')') : -1;
        if (close >= 0)
            text = text[(close + 1)..];
        var plain = new System.Text.StringBuilder(text.Length);
        int depth = 0;
        foreach (char c in text)
        {
            if (c == '(')
                depth++;
            else if (c == ')')
                depth = Math.Max(0, depth - 1);
            else if (depth == 0)
                plain.Append(c);
        }
        return plain
            .ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }

    static string Fold(string text)
    {
        var folded = new System.Text.StringBuilder(text.Length);
        foreach (char c in text.Normalize(System.Text.NormalizationForm.FormD))
            if (char.IsLetterOrDigit(c))
                folded.Append(char.ToLowerInvariant(c));
        return folded.ToString();
    }

    /// <summary>Levenshtein distance.</summary>
    static int Distance(string a, string b)
    {
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (int j = 0; j <= b.Length; j++)
            previous[j] = j;
        for (int i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            for (int j = 1; j <= b.Length; j++)
                current[j] = Math.Min(
                    Math.Min(current[j - 1] + 1, previous[j] + 1),
                    previous[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1)
                );
            (previous, current) = (current, previous);
        }
        return previous[b.Length];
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
