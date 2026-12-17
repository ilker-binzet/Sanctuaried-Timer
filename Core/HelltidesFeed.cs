using System.Net.Http.Headers;
using System.Text.Json;

namespace SanctuaryTimers;

public static class HelltidesFeed
{
    private const string Replica = "https://helltides-7e530-r{0}.firebaseio.com/";
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(6),
        MaxResponseContentBufferSize = 128_000
    };

    public static Task<RecurringObservation> FetchWorldBossAsync(CancellationToken cancellation) =>
        FetchAsync("world_boss", ParseRecurring, cancellation);

    public static Task<RecurringObservation> FetchLegionAsync(CancellationToken cancellation) =>
        FetchAsync("legion", ParseRecurring, cancellation);

    public static Task<HelltideObservation> FetchHelltideAsync(CancellationToken cancellation) =>
        FetchAsync("helltide", ParseHelltide, cancellation);

    private static async Task<T> FetchAsync<T>(string node, Func<string, T> parse, CancellationToken cancellation)
    {
        for (var replica = 1; ; replica++)
        {
            try
            {
                var address = string.Format(System.Globalization.CultureInfo.InvariantCulture, Replica, replica) + node + ".json";
                using var request = new HttpRequestMessage(HttpMethod.Get, address);
                request.Headers.UserAgent.ParseAdd("SanctuariedTimer/0.8");
                request.Headers.Accept.ParseAdd("application/json");
                request.Headers.CacheControl = new CacheControlHeaderValue { MaxAge = TimeSpan.FromSeconds(15) };
                using var response = await Client.SendAsync(request, cancellation);
                response.EnsureSuccessStatusCode();
                return parse(await response.Content.ReadAsStringAsync(cancellation));
            }
            catch (Exception ex) when (replica < 3 && !cancellation.IsCancellationRequested && RetryOnAnotherReplica(ex))
            {
                // Only retry temporary failures. A rate limit or access error stops this poll.
            }
        }
    }

    private static bool RetryOnAnotherReplica(Exception error) => error switch
    {
        HttpRequestException http => http.StatusCode is null || (int)http.StatusCode >= 500,
        OperationCanceledException or IOException or InvalidDataException or JsonException => true,
        _ => false
    };

    public static RecurringObservation ParseRecurring(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var start = ReadTime(root, "startTime") ?? throw new InvalidDataException("The event has no valid start time.");
        var next = ReadTime(root, "nextTime");
        var boss = ReadText(root, "boss");
        return new RecurringObservation(start, next > start ? next : null, boss, boss == null ? RegionName(ReadText(root, "zone")) : ReadBossRegion(root, boss));
    }

    private static string? ReadBossRegion(JsonElement root, string? boss)
    {
        var zones = ReadProperty(root, "zone");
        if (string.IsNullOrWhiteSpace(boss) || zones.ValueKind != JsonValueKind.Array)
            return null;

        foreach (var zone in zones.EnumerateArray())
            if (string.Equals(ReadText(zone, "boss"), boss, StringComparison.OrdinalIgnoreCase) &&
                ReadText(zone, "name") is { } region && !string.IsNullOrWhiteSpace(region))
                return RegionName(region) ?? region;
        return null;
    }

    public static HelltideObservation ParseHelltide(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var start = ReadTime(root, "startTime") ?? throw new InvalidDataException("The Helltide has no valid start time.");
        var end = ReadTime(root, "endTime");
        var region = RegionName(ReadText(root, "zone"));
        return new HelltideObservation(start, region, end > start ? end : null);
    }

    private static string? RegionName(string? value) =>
        value?.Trim().Replace(' ', '_').ToLowerInvariant() switch
        {
            "fractured_peaks" => "Fractured Peaks",
            "scosglen" => "Scosglen",
            "dry_steppes" => "Dry Steppes",
            "kehjistan" => "Kehjistan",
            "hawezar" => "Hawezar",
            "nahantu" => "Nahantu",
            "skovos" => "Skovos",
            _ => null
        };

    private static JsonElement ReadProperty(JsonElement value, string name) =>
        value.ValueKind == JsonValueKind.Object && value.TryGetProperty(name, out var field) ? field : default;

    private static string? ReadText(JsonElement value, string name)
    {
        var field = ReadProperty(value, name);
        return field.ValueKind == JsonValueKind.String ? field.GetString() : null;
    }

    private static DateTimeOffset? ReadTime(JsonElement value, string name)
    {
        var field = ReadProperty(value, name);
        if (field.ValueKind != JsonValueKind.String || field.GetString() is not { } text)
            return null;
        var explicitOffset = text.EndsWith('Z') ||
            (text.Length >= 6 && text[^6] is '+' or '-' && text[^3] == ':');
        return explicitOffset && field.TryGetDateTimeOffset(out var time) ? time.ToUniversalTime() : null;
    }
}
