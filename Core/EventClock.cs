namespace SanctuaryTimers;

public enum RecurringActivity { WorldBoss, Legion }
public enum RegionSource { Unavailable, Feed, Forecast }

public sealed record RecurringObservation(DateTimeOffset Start, DateTimeOffset? NextStart, string? Name = null, string? Region = null);
public sealed record HelltideObservation(DateTimeOffset Start, string? Region, DateTimeOffset? End = null);
public readonly record struct RecurringCountdown(DateTimeOffset Start, string? Name, bool Calculated, string? Region = null);
public readonly record struct RegionEstimate(string? Name, RegionSource Source);

public readonly record struct HelltideWindow(DateTimeOffset Start, DateTimeOffset NextStart, DateTimeOffset End,
    bool IsActive, bool EndReported)
{
    public DateTimeOffset CountdownTarget => IsActive ? End : NextStart;
}

public static class EventClock
{
    // RadMage Labs observed this base-game rotation. Blizzard documents the hourly starts.
    private static readonly DateTimeOffset RotationAnchor = new(2026, 12, 1, 18, 0, 0, TimeSpan.Zero);
    private static readonly string[] Regions = ["Scosglen", "Dry Steppes", "Kehjistan", "Hawezar", "Fractured Peaks"];
    private static readonly TimeSpan EstimatedBaseDuration = TimeSpan.FromMinutes(55);

    public static TimeSpan Period(RecurringActivity activity) => activity switch
    {
        RecurringActivity.WorldBoss => TimeSpan.FromMinutes(210),
        RecurringActivity.Legion => TimeSpan.FromMinutes(25),
        _ => throw new ArgumentOutOfRangeException(nameof(activity))
    };

    public static DateTimeOffset ProgressStart(RecurringActivity activity, RecurringObservation? observation, DateTimeOffset next) =>
        observation?.NextStart == next && observation.Start < next ? observation.Start : next - Period(activity);

    public static double ElapsedFraction(DateTimeOffset start, DateTimeOffset end, DateTimeOffset now) =>
        end <= start ? 0 : Math.Clamp((now - start) / (end - start), 0, 1);

    public static RecurringCountdown NextRecurring(RecurringActivity activity, RecurringObservation? observation,
        DateTimeOffset now)
    {
        if (observation is { } feed && feed.Start > now)
            return new RecurringCountdown(feed.Start, feed.Name, Calculated: false, Region: feed.Region);
        if (observation?.NextStart is { } next && next > now && next > observation.Start)
            return new RecurringCountdown(next, null, Calculated: false);

        // Blizzard specifies the intervals. The UTC phases were checked against the live schedules.
        var period = (long)Period(activity).TotalSeconds;
        var phase = activity == RecurringActivity.WorldBoss ? 10800 : 1200;
        long elapsed = (now.ToUnixTimeSeconds() - phase) % period;
        if (elapsed < 0)
            elapsed += period;
        return new RecurringCountdown(DateTimeOffset.FromUnixTimeSeconds(now.ToUnixTimeSeconds() + period - elapsed),
            null, Calculated: true);
    }

    public static HelltideWindow BaseHelltideWindow(IReadOnlyList<HelltideObservation> observations, DateTimeOffset now)
    {
        now = now.ToUniversalTime();
        var start = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, 0, 0, TimeSpan.Zero);
        var next = start.AddHours(1);
        var reported = observations.FirstOrDefault(item => item.Start == start)?.End;
        if (reported is { } end && end > start && end <= next)
            return new HelltideWindow(start, next, end, now < end, EndReported: true);

        var estimatedEnd = start + EstimatedBaseDuration;
        return new HelltideWindow(start, next, estimatedEnd, now < estimatedEnd, EndReported: false);
    }

    public static RegionEstimate RegionAt(DateTimeOffset start, IReadOnlyList<HelltideObservation> observations,
        bool allowForecast)
    {
        var match = observations.FirstOrDefault(item => item.Start == start);
        if (!string.IsNullOrWhiteSpace(match?.Region))
            return new RegionEstimate(match.Region, RegionSource.Feed);

        var elapsed = start - RotationAnchor;
        if (!allowForecast || elapsed < TimeSpan.Zero || elapsed.Ticks % TimeSpan.TicksPerHour != 0)
            return new RegionEstimate(null, RegionSource.Unavailable);

        // A conflicting observation corrects its own hour without shifting the rotation.
        var step = elapsed.Ticks / TimeSpan.TicksPerHour;
        return new RegionEstimate(Regions[step % Regions.Length], RegionSource.Forecast);
    }

    public static string Countdown(DateTimeOffset target, DateTimeOffset now)
    {
        var seconds = (long)Math.Ceiling(Math.Max(0, (target - now).TotalSeconds));
        return seconds >= 3600
            ? $"{seconds / 3600}:{seconds / 60 % 60:00}:{seconds % 60:00}"
            : $"{seconds / 60:00}:{seconds % 60:00}";
    }
}
