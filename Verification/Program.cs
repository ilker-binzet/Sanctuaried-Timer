using System.Text.Json;
using SanctuaryTimers;

var now = DateTimeOffset.Parse("2026-12-01T18:59:58Z");
const string page = """
<script id="__NUXT_DATA__" type="application/json">
[{"world_boss":1,"legion":2,"helltide":3},[4],[5],[6],
{"startTime":7,"boss":8},{"startTime":9},{"startTime":10},
"2026-12-01T20:30:00Z","Ashava","2026-12-01T19:05:00Z","2026-12-01T19:00:00Z"]
</script>
""";
var schedule = HelltidesSchedule.Parse(page, now);
Check(schedule.WorldBoss.Single().Boss == "Ashava", "World Boss name");
Check(schedule.Legion.Single().Start.Minute == 5, "Legion schedule");
Check(schedule.Helltide.Single().Start.Hour == 19, "Helltide schedule");

var region = HelltidesSchedule.ParseRegion("""
{"startTime":"2026-12-01T18:00:00.000Z","endTime":"2026-12-01T18:55:00.000Z","zone":"kehjistan"}
""");
var (current, next) = EventClock.BaseHelltide(schedule, now);
Check(EventClock.RegionLabel(current, [region]) == "Kehjistan · canlı veri", "Timestamp-matched live region");
Check(EventClock.RegionLabel(next, [region]) == "Dry Steppes · tahmin", "An outlier does not shift the forecast");
Check(EventClock.RegionLabel(next, []) == "Dry Steppes · tahmin", "Community rotation fallback");
var upcoming = new ScheduledEvent(next.Start, Region: "Fractured Peaks");
Check(EventClock.RegionLabel(next, [region, upcoming]) == "Fractured Peaks · canlı veri", "Live data overrides forecast");
Check(EventClock.Countdown(next.Start, now) == "00:02", "Countdown ending");
Check(EventClock.Countdown(now.AddMinutes(95), now) == "1:35:00", "Hours and minutes");
var end = DateTimeOffset.Parse("2026-12-01T18:55:00Z");
var active = EventClock.BaseHelltideWindow(schedule, [region], end.AddSeconds(-1));
Check(active.IsActive && active.EndReported && active.CountdownTarget == end, "Active countdown uses the reported end");
var gap = EventClock.BaseHelltideWindow(schedule, [region], end);
Check(!gap.IsActive && gap.EndReported && gap.CountdownTarget == next.Start, "Countdown switches at the reported end");
var estimated = EventClock.BaseHelltideWindow(schedule, [], now);
Check(!estimated.EndReported && estimated.End == end, "Missing end falls back to an estimate");
var fullHour = EventClock.BaseHelltideWindow(schedule, [region with { End = next.Start }], now);
Check(fullHour.IsActive && fullHour.EndReported, "A reported full hour overrides the estimate");
var invalidEnd = EventClock.BaseHelltideWindow(schedule, [region with { End = next.Start.AddMinutes(1) }], now);
Check(!invalidEnd.EndReported && invalidEnd.End == end, "An end outside the event window is ignored");
var previousCache = JsonSerializer.Deserialize<ScheduledEvent>(
    """{"Start":"2026-12-01T18:00:00+00:00","Region":"Kehjistan"}""")!;
var cached = EventClock.BaseHelltideWindow(schedule, [previousCache], now);
Check(!cached.EndReported && cached.End == end, "Old cached records still work without an end time");
var offHour = new ScheduledEvent(current.Start.AddMinutes(30));
Check(EventClock.RegionLabel(offHour, []) == "Bölge bilinmiyor", "Base forecast does not drift into expansion slots");
var rolled = EventClock.BaseHelltide(schedule, next.Start);
Check(rolled.Current.Start == next.Start && rolled.Next.Start == next.Start.AddHours(1), "Hourly rollover");
Check(EventClock.Next(schedule.Legion, schedule.Legion[0].Start) is null, "Expired events are removed");
try
{
    HelltidesSchedule.Parse("<html>Unavailable</html>", now);
    throw new Exception("Invalid response was accepted.");
}
catch (InvalidDataException) { }
Console.WriteLine("PASS: schedule parsing, live region, forecast, rollover, and countdowns.");

if (args.Contains("--live"))
{
    var liveSchedule = HelltidesSchedule.FetchAsync(CancellationToken.None);
    var liveRegion = HelltidesSchedule.FetchRegionAsync(CancellationToken.None);
    await Task.WhenAll(liveSchedule, liveRegion);
    var events = await liveSchedule;
    var observed = await liveRegion;
    Console.WriteLine($"PASS: live schedule ({events.WorldBoss.Length} world bosses, " +
        $"{events.Legion.Length} legions, {events.Helltide.Length} Helltides).");
    Console.WriteLine($"PASS: live source reported {observed.Region} for {observed.Start:O}, end {observed.End:O}.");
}

static void Check(bool condition, string detail)
{
    if (!condition)
        throw new InvalidOperationException(detail);
}
