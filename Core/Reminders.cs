namespace SanctuaryTimers;

public enum AlertChannel { Smart, Overlay, Windows, Both }
public enum AlertSize { Mini, Compact, Standard }
public enum AlertStyle { Minimal, Gothic }
public enum AlertPosition { TopLeft, TopCenter, TopRight, BottomLeft, BottomCenter, BottomRight }
public record Reminder(EventKind Kind, bool End, int Minutes, bool Enabled = true)
{
    public bool Matches(Reminder other) => Kind == other.Kind && End == other.End && Minutes == other.Minutes;
    public bool Valid => Enum.IsDefined(Kind) && (!End || Kind == EventKind.Helltide) && Minutes is >= -1440 and <= 1440;
}

public sealed record NotificationOptions
{
    public bool Enabled { get; init; }
    public bool OutsideGame { get; init; }
    public AlertChannel Channel { get; init; }
    public AlertStyle Style { get; init; }
    public AlertSize Size { get; init; } = AlertSize.Compact;
    public AlertPosition Position { get; init; } = AlertPosition.TopRight;
    public int Scale { get; init; } = 100;
    public int Seconds { get; init; } = 7;
    public bool Sound { get; init; }
    public int Volume { get; init; } = 60;
    public bool LastMinute { get; init; } = true;
    public bool ClosingFlash { get; init; } = true;
    public EventKind[] Active { get; init; } = Enum.GetValues<EventKind>();
    public Reminder[] Rules { get; init; } =
    [
        new(EventKind.Helltide, false, 0), new(EventKind.Helltide, true, -5),
        new(EventKind.Helltide, true, 0), new(EventKind.WorldBoss, false, -5),
        new(EventKind.Legion, false, -2)
    ];

    public NotificationOptions Normalize() => this with
    {
        Channel = Enum.IsDefined(Channel) ? Channel : AlertChannel.Smart,
        Position = Enum.IsDefined(Position) ? Position : AlertPosition.TopRight,
        Size = Enum.IsDefined(Size) ? Size : AlertSize.Compact,
        Style = Enum.IsDefined(Style) ? Style : AlertStyle.Minimal,
        Scale = Math.Clamp(Scale, 70, 125), Seconds = Math.Clamp(Seconds, 3, 30), Volume = Math.Clamp(Volume, 0, 100),
        Active = (Active ?? []).Where(k => Enum.IsDefined(k)).Distinct().ToArray(),
        Rules = (Rules ?? []).Where(r => r is { Valid: true }).DistinctBy(r => (r.Kind, r.End, r.Minutes)).ToArray()
    };

    public bool Tracks(EventKind kind) => Enabled && Active.Contains(kind) && Rules.Any(r => r.Enabled && r.Kind == kind);

    public (bool Overlay, bool Windows) Route(bool focused, bool running)
    {
        if (!Enabled || (!focused && !running && !OutsideGame)) return default;
        return (focused && Channel != AlertChannel.Windows,
            Channel is AlertChannel.Windows or AlertChannel.Both || Channel == AlertChannel.Smart && !focused);
    }
}

public record EventNotice(Reminder Rule, DateTimeOffset Start, DateTimeOffset Target,
    string? Name, string? Region, string? NextRegion = null)
{
    public DateTimeOffset Due => Target.AddMinutes(Rule.Minutes);
    public string Key => $"{Rule.Kind}-{Start.ToUnixTimeSeconds()}-{Rule.End}-{Rule.Minutes}";
}

public static class Reminders
{
    // Move the evaluation interval, not the countdown. This also finds a spawn after the HUD has rolled over.
    public static IEnumerable<EventNotice> Due(NotificationOptions options, DateTimeOffset since, DateTimeOffset now,
        IReadOnlyList<HelltideObservation> zones, RecurringObservation? boss, RecurringObservation? legion,
        IReadOnlyList<RecurringObservation> priorBoss, IReadOnlyList<RecurringObservation> priorLegion)
    {
        if (!options.Enabled || now <= since) yield break;
        if (since < now.AddSeconds(-65)) since = now.AddSeconds(-65);
        foreach (var rule in options.Rules)
        {
            if (!rule.Enabled || !options.Active.Contains(rule.Kind)) continue;
            var from = since.AddMinutes(-rule.Minutes);
            var to = now.AddMinutes(-rule.Minutes);
            if (rule.Kind == EventKind.Helltide)
            {
                foreach (var hour in new[] { from, to }.Select(t => EventClock.BaseHelltideWindow(zones, t)).DistinctBy(h => h.Start))
                {
                    var target = rule.End ? hour.End : hour.Start;
                    if (target <= from || target > to) continue;
                    yield return new EventNotice(rule, hour.Start, target, null,
                        EventClock.RegionAt(hour.Start, zones, hour.Start > now).Name,
                        rule.End ? EventClock.RegionAt(hour.NextStart, zones, true).Name : null);
                }
                continue;
            }

            var isBoss = rule.Kind == EventKind.WorldBoss;
            var activity = isBoss ? RecurringActivity.WorldBoss : RecurringActivity.Legion;
            var feed = isBoss ? boss : legion;
            var history = isBoss ? priorBoss : priorLegion;
            var match = history.Append(feed).LastOrDefault(item => item != null && item.Start > from && item.Start <= to);
            var start = match?.Start ?? EventClock.NextRecurring(activity, feed, from).Start;
            // A newly published future spawn can replace the report for a post-start reminder.
            if (start > to && feed?.Start > to && rule.Minutes >= 0)
            {
                var period = EventClock.Period(activity);
                var cycles = (feed.Start - from - TimeSpan.FromTicks(1)).Ticks / period.Ticks;
                start = feed.Start - period * cycles;
            }
            if (start > from && start <= to)
                yield return new EventNotice(rule, start, start, match?.Name, match?.Region);
        }
    }
}
