using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SanctuaryTimers;

public sealed record ScheduledEvent(DateTimeOffset Start, string? Boss = null, string? Region = null,
    DateTimeOffset? End = null);

public sealed record HelltideWindow(ScheduledEvent Current, ScheduledEvent Next, DateTimeOffset End,
    bool IsActive, bool EndReported)
{
    public DateTimeOffset CountdownTarget => IsActive ? End : Next.Start;
}

public sealed record EventSchedule(
    DateTimeOffset FetchedAt, ScheduledEvent[] WorldBoss, ScheduledEvent[] Legion, ScheduledEvent[] Helltide)
{
    public bool Covers(DateTimeOffset now) =>
        WorldBoss.Any(entry => entry.Start > now) && Legion.Any(entry => entry.Start > now)
        && Helltide.Any(entry => entry.Start > now);
}

public static class HelltidesSchedule
{
    public const string Address = "https://helltides.com/schedule";
    public const string RegionAddress = "https://helltides-7e530-r1.firebaseio.com/helltide.json";
    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromSeconds(12),
        MaxResponseContentBufferSize = 2_000_000
    };
    private static readonly Regex Payload = new(
        """<script\b[^>]*\bid\s*=\s*["']__NUXT_DATA__["'][^>]*>(?<json>[\s\S]*?)</script\s*>""",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    public static async Task<EventSchedule> FetchAsync(CancellationToken cancellationToken)
    {
        return Parse(await FetchTextAsync(Address, cancellationToken), DateTimeOffset.UtcNow);
    }

    public static async Task<ScheduledEvent> FetchRegionAsync(CancellationToken cancellationToken)
    {
        return ParseRegion(await FetchTextAsync(RegionAddress, cancellationToken));
    }

    private static async Task<string> FetchTextAsync(string address, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        request.Headers.UserAgent.ParseAdd("SanctuaryTimers/1.0");
        request.Headers.CacheControl = new CacheControlHeaderValue
        {
            MaxAge = address == RegionAddress ? TimeSpan.FromSeconds(15) : TimeSpan.FromMinutes(2)
        };
        using var response = await Client.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadAsStringAsync(cancellationToken);
    }

    public static ScheduledEvent ParseRegion(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("startTime", out var time) || time.ValueKind != JsonValueKind.String ||
            !time.TryGetDateTimeOffset(out var start) ||
            !root.TryGetProperty("zone", out var zone) || zone.ValueKind != JsonValueKind.String)
            throw new InvalidDataException("Helltide bölge akışı henüz geçerli bir bölge döndürmedi.");

        var region = zone.GetString() switch
        {
            "fractured_peaks" => "Fractured Peaks",
            "scosglen" => "Scosglen",
            "dry_steppes" => "Dry Steppes",
            "kehjistan" => "Kehjistan",
            "hawezar" => "Hawezar",
            "nahantu" => "Nahantu",
            "skovos" => "Skovos",
            _ => throw new InvalidDataException("Helltide bölgesi tanınamadı.")
        };
        DateTimeOffset? end = root.TryGetProperty("endTime", out var endTime) &&
            endTime.ValueKind == JsonValueKind.String && endTime.TryGetDateTimeOffset(out var reportedEnd)
            && reportedEnd > start ? reportedEnd.ToUniversalTime() : null;
        return new ScheduledEvent(start.ToUniversalTime(), Region: region, End: end);
    }

    public static EventSchedule Parse(string html, DateTimeOffset fetchedAt)
    {
        var payload = Payload.Match(html);
        if (!payload.Success)
            throw new InvalidDataException("Helltides.com takvimi bulunamadı.");

        using var document = JsonDocument.Parse(payload.Groups["json"].Value);
        var values = document.RootElement;
        if (values.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("Helltides.com takviminin biçimi değişti.");

        foreach (var value in values.EnumerateArray())
        {
            if (value.ValueKind != JsonValueKind.Object ||
                !value.TryGetProperty("world_boss", out var boss) ||
                !value.TryGetProperty("legion", out var legion) ||
                !value.TryGetProperty("helltide", out var helltide))
                continue;

            var schedule = new EventSchedule(fetchedAt,
                ReadEvents(values, boss), ReadEvents(values, legion), ReadEvents(values, helltide));
            if (schedule.Covers(fetchedAt))
                return schedule;
        }

        throw new InvalidDataException("Helltides.com henüz geçerli bir etkinlik takvimi döndürmedi.");
    }

    private static ScheduledEvent[] ReadEvents(JsonElement values, JsonElement reference)
    {
        var list = Resolve(values, reference);
        if (list.ValueKind != JsonValueKind.Array)
            return [];

        var events = new List<ScheduledEvent>();
        foreach (var item in list.EnumerateArray())
        {
            var value = Resolve(values, item);
            if (!DateTimeOffset.TryParse(ReadText(values, value, "startTime"), CultureInfo.InvariantCulture,
                    DateTimeStyles.RoundtripKind, out var start))
                continue;

            string? region = ReadText(values, value, "region");
            if (value.TryGetProperty("zone", out var zone))
            {
                var names = Resolve(values, zone);
                region ??= names.ValueKind switch
                {
                    JsonValueKind.String => names.GetString(),
                    JsonValueKind.Array when names.GetArrayLength() == 1 =>
                        ReadText(values, Resolve(values, names[0]), "name"),
                    _ => null
                };
            }

            events.Add(new ScheduledEvent(start.ToUniversalTime(), ReadText(values, value, "boss"), region));
        }
        return events.OrderBy(entry => entry.Start).DistinctBy(entry => entry.Start).ToArray();
    }

    private static string? ReadText(JsonElement values, JsonElement item, string property)
    {
        if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty(property, out var reference))
            return null;
        var value = Resolve(values, reference);
        return value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }

    private static JsonElement Resolve(JsonElement values, JsonElement reference) =>
        reference.ValueKind == JsonValueKind.Number && reference.TryGetInt32(out var index) &&
        index >= 0 && index < values.GetArrayLength() ? values[index] : default;
}

public static class EventClock
{
    // Base-game rotation observed by RadMage Labs. Blizzard specifies the cadence.
    private static readonly DateTimeOffset RotationAnchor = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);
    private static readonly string[] Regions = ["Scosglen", "Dry Steppes", "Kehjistan", "Hawezar", "Fractured Peaks"];
    private static readonly TimeSpan EstimatedBaseDuration = TimeSpan.FromMinutes(55);

    public static (ScheduledEvent Current, ScheduledEvent Next) BaseHelltide(
        EventSchedule? schedule, DateTimeOffset now)
    {
        now = now.ToUniversalTime();
        var currentStart = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var nextStart = currentStart.AddHours(1);
        return (HelltideAt(schedule, currentStart), HelltideAt(schedule, nextStart));
    }

    private static ScheduledEvent HelltideAt(EventSchedule? schedule, DateTimeOffset start) =>
        schedule?.Helltide.FirstOrDefault(entry => entry.Start == start) ?? new ScheduledEvent(start);

    public static HelltideWindow BaseHelltideWindow(EventSchedule? schedule,
        IReadOnlyList<ScheduledEvent> observations, DateTimeOffset now)
    {
        var (current, next) = BaseHelltide(schedule, now);
        var observedEnd = observations.FirstOrDefault(item => item.Start == current.Start)?.End;
        if (observedEnd is { } end && end > current.Start && end <= next.Start)
            return new HelltideWindow(current, next, end, now < end, EndReported: true);

        var estimatedEnd = current.Start + EstimatedBaseDuration;
        return new HelltideWindow(current, next, estimatedEnd, now < estimatedEnd, EndReported: false);
    }

    public static string RegionLabel(ScheduledEvent entry, IReadOnlyList<ScheduledEvent> observations)
    {
        var observed = observations.FirstOrDefault(item => item.Start == entry.Start);
        if (observed?.Region is { } liveRegion)
            return liveRegion + " · canlı veri";
        if (!string.IsNullOrWhiteSpace(entry.Region))
            return entry.Region;
        var elapsed = entry.Start - RotationAnchor;
        if (elapsed < TimeSpan.Zero || elapsed.Ticks % TimeSpan.TicksPerHour != 0)
            return "Bölge bilinmiyor";

        // One conflicting observation corrects its own hour, not the phase of the remaining hours.
        var step = elapsed.Ticks / TimeSpan.TicksPerHour;
        return Regions[step % Regions.Length] + " · tahmin";
    }

    public static ScheduledEvent? Next(IReadOnlyList<ScheduledEvent>? events, DateTimeOffset now) =>
        events?.FirstOrDefault(entry => entry.Start > now);

    public static string Countdown(DateTimeOffset target, DateTimeOffset now)
    {
        var seconds = (long)Math.Ceiling(Math.Max(0, (target - now).TotalSeconds));
        return seconds >= 3600
            ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
            : $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
