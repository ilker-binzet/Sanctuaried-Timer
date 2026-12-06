namespace SanctuaryTimers;

public enum EventKind { Helltide, WorldBoss, Legion }
public sealed record EventRowOption(EventKind Kind, bool Visible = true, bool Pinned = false);

public static class TrackedEvents
{
    // Preserve valid saved choices and append events introduced in newer releases.
    public static EventRowOption[] Restore(IEnumerable<EventRowOption?>? saved)
    {
        var rows = (saved ?? []).OfType<EventRowOption>().Where(r => Enum.IsDefined(r.Kind))
            .Concat(Enum.GetValues<EventKind>().Select(kind => new EventRowOption(kind)))
            .DistinctBy(r => r.Kind).OrderByDescending(r => r.Pinned).ToArray();
        if (!rows.Any(r => r.Visible)) rows[0] = rows[0] with { Visible = true };
        return rows;
    }

    public static EventRowOption[] SetVisible(EventRowOption[] rows, EventKind kind, bool visible)
    {
        if (!visible && !rows.Any(r => r.Kind != kind && r.Visible)) return rows;
        return rows.Select(r => r.Kind == kind ? r with { Visible = visible } : r).ToArray();
    }

    public static EventRowOption[] SetPinned(EventRowOption[] rows, EventKind kind, bool pinned) =>
        rows.Select(r => r.Kind == kind ? r with { Pinned = pinned } : r).OrderByDescending(r => r.Pinned).ToArray();

    public static bool CanMove(EventRowOption[] rows, int index, int direction)
    {
        var to = index + direction;
        return direction is -1 or 1 && index >= 0 && index < rows.Length && to >= 0 && to < rows.Length
            && rows[to].Pinned == rows[index].Pinned;
    }

    public static EventRowOption[] Move(EventRowOption[] rows, EventKind kind, int direction)
    {
        var from = Array.FindIndex(rows, r => r.Kind == kind);
        if (!CanMove(rows, from, direction)) return rows;
        var copy = (EventRowOption[])rows.Clone();
        (copy[from], copy[from + direction]) = (copy[from + direction], copy[from]);
        return copy;
    }
}
