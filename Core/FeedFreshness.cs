namespace SanctuaryTimers;

public static class FeedFreshness
{
    // Recheck complete observations periodically so a provider correction can still reach the HUD.
    private static readonly TimeSpan Complete = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Incomplete = TimeSpan.FromMinutes(1);

    public static DateTimeOffset Recurring(DateTimeOffset checkedAt, RecurringObservation? value, bool requireBossDetails)
    {
        if (value is null)
            return checkedAt + Incomplete;
        if (value.Start <= checkedAt)
            return value.NextStart is { } next && next > checkedAt
                ? Earlier(next, checkedAt + Incomplete) : checkedAt + Incomplete;
        var complete = !requireBossDetails || (value.Name != null && value.Region != null);
        return Earlier(value.Start, checkedAt + (complete ? Complete : Incomplete));
    }

    public static DateTimeOffset Helltide(DateTimeOffset checkedAt, IReadOnlyList<HelltideObservation> history)
    {
        var slot = EventClock.BaseHelltideWindow(history, checkedAt);
        var known = slot.EndReported && history.Any(entry => entry.Start == slot.Start && entry.Region != null);
        return Earlier(slot.CountdownTarget, checkedAt + (known ? Complete : Incomplete));
    }

    public static TimeSpan RetryAfter(int failures) =>
        TimeSpan.FromMinutes(Math.Min(2 << Math.Clamp(failures - 1, 0, 3), 10));

    private static DateTimeOffset Earlier(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;
}
