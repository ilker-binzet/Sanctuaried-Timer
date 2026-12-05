using System.Runtime.InteropServices;

namespace SanctuaryTimers;

[StructLayout(LayoutKind.Sequential)]
public readonly record struct OverlayRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;
    public int Height => Bottom - Top;

    public OverlayRect Union(OverlayRect other) => new(Math.Min(Left, other.Left), Math.Min(Top, other.Top),
        Math.Max(Right, other.Right), Math.Max(Bottom, other.Bottom));
}

public sealed record OverlayOffset(int Right, int Bottom)
{
    public static OverlayOffset Default { get; } = new(21, 36);

    public static OverlayOffset FromPanel(OverlayRect game, OverlayRect panel) =>
        new(Math.Max(0, game.Right - panel.Right), Math.Max(0, game.Bottom - panel.Bottom));
}

public static class OverlayPlacement
{
    public static OverlayRect AnchoredPanel(OverlayRect game, OverlayOffset offset, int width, int height) =>
        Fit(game, game.Right - width - offset.Right, game.Bottom - height - offset.Bottom, width, height);

    public static OverlayRect StartupHint(OverlayRect game, int width, int height) =>
        Fit(game, game.Left + (game.Width - width) / 2, game.Top + game.Height / 9, width, height);

    public static OverlayRect Fit(OverlayRect game, int x, int y, int width, int height)
    {
        var left = Math.Clamp(x, game.Left, Math.Max(game.Left, game.Right - width));
        var top = Math.Clamp(y, game.Top, Math.Max(game.Top, game.Bottom - height));
        return new OverlayRect(left, top, left + width, top + height);
    }

    public static OverlayRect Settings(OverlayRect game, OverlayRect panel, int width, int height, int gap)
    {
        var below = panel.Bottom + gap;
        var above = panel.Top - gap - height;
        if (below + height <= game.Bottom)
            return Fit(game, panel.Right - width, below, width, height);
        if (above >= game.Top)
            return Fit(game, panel.Right - width, above, width, height);
        if (panel.Left - gap - width >= game.Left)
            return Fit(game, panel.Left - gap - width, panel.Top, width, height);
        if (panel.Right + gap + width <= game.Right)
            return Fit(game, panel.Right + gap, panel.Top, width, height);

        // In a small client, overlap the smaller part of the panel and keep the settings reachable.
        var y = game.Bottom - panel.Bottom >= panel.Top - game.Top ? below : above;
        return Fit(game, panel.Right - width, y, width, height);
    }
}
