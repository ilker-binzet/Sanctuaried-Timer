namespace SanctuaryTimers;

// These numeric values are stored in appearance.json. Legacy palettes fall back to the layout palette.
internal enum OverlayTheme { Charcoal = 0, Hellfire = 1, LayoutDefault = 3 }
internal enum OverlayLayout { Classic = 0, Obsidian = 1 }
internal enum OverlayDensity { Standard, Compact, Minimal }

internal sealed record OverlayPalette(string Surface, string Low, string Card, string High, string Raised,
    string Floor, string Edge, string Outline, string Text, string Muted, string Helltide, string Boss,
    string Legion, string PrimaryContainer, string LiveSurface, string LiveText)
{
    internal static OverlayPalette For(OverlayTheme theme) => theme switch
    {
        OverlayTheme.Charcoal => new("#15181C", "#1B1F25", "#22272F", "#2B313B", "#2B313B", "#0E1013",
            "#343B46", "#8B95A5", "#F1F5F9", "#B2BCCB", "#F59E0B", "#5EEAD4", "#93C5FD", "#D97706", "#991B1B", "#FEE2E2"),
        OverlayTheme.Hellfire => new("#170B0C", "#1E0E10", "#281214", "#36181B", "#36181B", "#0F0708",
            "#4A2225", "#A87B7E", "#FFF0F0", "#D6B4B6", "#FF453A", "#FF9F0A", "#FF6B8B", "#D7261E", "#9E1418", "#FFE5E5"),
        _ => new("#131013", "#171316", "#1C171B", "#241E22", "#2F272C", "#0C0A0C",
            "#332A30", "#8C7E78", "#F2EAE4", "#B8ACA6", "#FF5C47", "#F5B841", "#A78BFA", "#D93829", "#8A1814", "#FFDAD6")
    };
}
