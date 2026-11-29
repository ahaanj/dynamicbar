using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;

namespace DynamicBar.Core;

internal sealed record City(int Id, string Name, string Region, string Country, double Latitude, double Longitude)
{
    public string Label => string.Join(", ", new[] { Name, Region, Country }.Where(x => !string.IsNullOrWhiteSpace(x)).Distinct());
}
internal sealed record Conditions(int CityId, double Temperature, double High, double Low, int Code, DateTimeOffset Updated)
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);
    public bool Fresh(DateTimeOffset now) => now >= Updated && now - Updated < Interval;
    public string Summary => Code switch
    {
        0 => "Clear sky",
        1 => "Mainly clear",
        2 => "Partly cloudy",
        3 => "Overcast",
        45 or 48 => "Fog",
        51 or 53 or 55 => "Drizzle",
        56 or 57 => "Freezing drizzle",
        61 or 63 or 65 => "Rain",
        66 or 67 => "Freezing rain",
        71 or 73 or 75 or 77 => "Snow",
        80 or 81 or 82 => "Rain showers",
        85 or 86 => "Snow showers",
        95 or 96 or 99 => "Thunderstorms",
        _ => "Conditions unavailable"
    };
}
internal interface IWeatherService
{
    Task<City[]> Search(string name, CancellationToken token);
    Task<Conditions> Get(City city, CancellationToken token);
}
internal sealed class OpenMeteo(HttpClient http, TimeProvider clock) : IWeatherService
{
    public async Task<City[]> Search(string name, CancellationToken token)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search?count=10&language=en&name=" + Uri.EscapeDataString(name.Trim());
        var root = await http.GetFromJsonAsync<JsonElement>(url, token);
        if (!root.TryGetProperty("results", out var list)) return [];
        return list.EnumerateArray().Select(c => new City(c.GetProperty("id").GetInt32(), c.GetProperty("name").GetString()!,
            Optional(c, "admin1"), Optional(c, "country"), c.GetProperty("latitude").GetDouble(), c.GetProperty("longitude").GetDouble())).ToArray();
    }
    private static string Optional(JsonElement item, string key) => item.TryGetProperty(key, out var value) ? value.GetString() ?? "" : "";
    public async Task<Conditions> Get(City city, CancellationToken token)
    {
        var url = FormattableString.Invariant($"https://api.open-meteo.com/v1/forecast?latitude={city.Latitude}&longitude={city.Longitude}&current=temperature_2m,weather_code&daily=temperature_2m_max,temperature_2m_min&temperature_unit=celsius&timezone=auto&forecast_days=1");
        var root = await http.GetFromJsonAsync<JsonElement>(url, token);
        var current = root.GetProperty("current"); var daily = root.GetProperty("daily");
        return new(city.Id, current.GetProperty("temperature_2m").GetDouble(), daily.GetProperty("temperature_2m_max")[0].GetDouble(),
            daily.GetProperty("temperature_2m_min")[0].GetDouble(), current.GetProperty("weather_code").GetInt32(), clock.GetUtcNow());
    }
}
internal sealed record WeatherReading(Conditions? Value, bool Cached, string? Error);
internal sealed class WeatherRepository(IWeatherService service, TimeProvider clock)
{
    public async Task<WeatherReading> Read(City city, Conditions? previous, CancellationToken token)
    {
        var cache = previous?.CityId == city.Id ? previous : null;
        if (cache?.Fresh(clock.GetUtcNow()) == true) return new(cache, true, null);
        try { return new(await service.Get(city, token), false, null); }
        catch (Exception e) when (!token.IsCancellationRequested && (e is HttpRequestException or OperationCanceledException
            or JsonException or KeyNotFoundException or InvalidOperationException or IndexOutOfRangeException or ArgumentOutOfRangeException or FormatException))
        { return new(cache, cache != null, "Weather unavailable. Check your connection."); }
    }
}
