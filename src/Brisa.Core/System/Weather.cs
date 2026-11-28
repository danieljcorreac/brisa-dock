using System.Globalization;
using System.Text.Json;

namespace Brisa.Core;

public record WeatherLocation(string Name, string Region, double Latitude, double Longitude);

public record WeatherCache(WeatherLocation Location, WeatherReading Reading);

public record WeatherReading(
    double Temperature,
    double? Low,
    double? High,
    int Code,
    bool IsDay,
    DateTimeOffset UpdatedAt
)
{
    // Persisted text: this get-only property is serialized into the cached reading in
    // dock-cache.json, so moving it out of Core would change the stored file format.
    public string Description =>
        Code switch
        {
            0 => "Despejado",
            1 or 2 => "Parcialmente nublado",
            3 => "Nublado",
            45 or 48 => "Niebla",
            >= 51 and <= 57 => "Llovizna",
            >= 61 and <= 67 => "Lluvia",
            >= 71 and <= 77 => "Nieve",
            >= 80 and <= 82 => "Chubascos",
            >= 85 and <= 86 => "Nieve",
            >= 95 => "Tormenta",
            _ => "Tiempo variable",
        };
}

/// <param name="clock">Time source for reading timestamps; defaults to the system clock.</param>
public sealed class OpenMeteoWeather(TimeProvider? clock = null)
{
    static readonly HttpClient http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public async Task<IReadOnlyList<WeatherLocation>> SearchAsync(
        string city,
        CancellationToken token
    )
    {
        string url =
            "https://geocoding-api.open-meteo.com/v1/search?count=5&language=es&name="
            + Uri.EscapeDataString(city.Trim());
        using var data = JsonDocument.Parse(await http.GetStringAsync(url, token));
        return ParsePlaces(data.RootElement, city.Trim());
    }

    /// <summary>
    /// Reads geocoding results, skipping entries without finite coordinates. A missing name
    /// falls back to <paramref name="fallbackName"/>; region is "admin1, country" when present.
    /// </summary>
    public static IReadOnlyList<WeatherLocation> ParsePlaces(JsonElement data, string fallbackName)
    {
        List<WeatherLocation> places = [];
        if (
            data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("results", out var results)
            || results.ValueKind != JsonValueKind.Array
        )
            return places;
        foreach (var r in results.EnumerateArray())
        {
            if (
                r.ValueKind != JsonValueKind.Object
                || !TryCoordinate(r, "latitude", 90, out double latitude)
                || !TryCoordinate(r, "longitude", 180, out double longitude)
            )
                continue;
            string name = Text(r, "name") is { Length: > 0 } found ? found : fallbackName;
            string region = string.Join(
                ", ",
                new[] { Text(r, "admin1"), Text(r, "country") }.Where(v => v.Length > 0)
            );
            places.Add(new(name, region, latitude, longitude));
        }
        return places;
    }

    static string Text(JsonElement item, string key) =>
        item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? "").Trim()
            : "";

    static bool TryCoordinate(JsonElement item, string key, double limit, out double result)
    {
        result = 0;
        return item.TryGetProperty(key, out var value)
            && value.ValueKind == JsonValueKind.Number
            && value.TryGetDouble(out result)
            && double.IsFinite(result)
            && Math.Abs(result) <= limit;
    }

    public async Task<WeatherReading> FetchAsync(WeatherLocation place, CancellationToken token)
    {
        string coordinates =
            "latitude="
            + place.Latitude.ToString(CultureInfo.InvariantCulture)
            + "&longitude="
            + place.Longitude.ToString(CultureInfo.InvariantCulture);
        string url =
            "https://api.open-meteo.com/v1/forecast?"
            + coordinates
            + "&current=temperature_2m,weather_code,is_day&daily=temperature_2m_max,temperature_2m_min&forecast_days=1&timezone=auto&temperature_unit=celsius";
        using var data = JsonDocument.Parse(await http.GetStringAsync(url, token));
        return Parse(data.RootElement, (clock ?? TimeProvider.System).GetLocalNow());
    }

    public static WeatherReading Parse(JsonElement data, DateTimeOffset now)
    {
        if (
            data.ValueKind != JsonValueKind.Object
            || !data.TryGetProperty("current", out var current)
            || current.ValueKind != JsonValueKind.Object
            || !current.TryGetProperty("temperature_2m", out var temperature)
            || temperature.ValueKind != JsonValueKind.Number
            || !temperature.TryGetDouble(out double degrees)
            || !double.IsFinite(degrees)
        )
            throw new JsonException("No current temperature.");
        int code =
            current.TryGetProperty("weather_code", out var wc)
            && wc.ValueKind == JsonValueKind.Number
            && wc.TryGetInt32(out int value)
                ? value
                : -1;
        bool day =
            current.TryGetProperty("is_day", out var dayValue)
            && dayValue.ValueKind == JsonValueKind.Number
            && dayValue.TryGetInt32(out int isDay)
            && isDay == 1;
        double? ReadDaily(string key)
        {
            if (
                data.TryGetProperty("daily", out var daily)
                && daily.ValueKind == JsonValueKind.Object
                && daily.TryGetProperty(key, out var values)
                && values.ValueKind == JsonValueKind.Array
                && values.GetArrayLength() > 0
                && values[0].ValueKind == JsonValueKind.Number
                && values[0].TryGetDouble(out double result)
                && double.IsFinite(result)
            )
                return result;
            return null;
        }
        return new(
            degrees,
            ReadDaily("temperature_2m_min"),
            ReadDaily("temperature_2m_max"),
            code,
            day,
            now
        );
    }
}
