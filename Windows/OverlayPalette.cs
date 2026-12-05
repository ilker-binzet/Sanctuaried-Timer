namespace SanctuaryTimers;

internal enum OverlayTheme { Charcoal, Ember, Night, LayoutDefault, Aubergine }
internal enum OverlayLayout { Classic, Eggplant }
internal enum OverlayDensity { Standard, Compact, Minimal }

internal sealed record OverlayPalette(string Surface, string Text, string Muted, string Edge, string Accent)
{
    internal static OverlayPalette For(OverlayTheme theme, OverlayLayout layout) => theme switch
    {
        OverlayTheme.Ember => new("#261B17", "#F9EEE4", "#C6AA99", "#715044", "#FFA37D"),
        OverlayTheme.Night => new("#1B2432", "#EDF2FA", "#B0BED1", "#4D6079", "#A2C9FF"),
        OverlayTheme.Aubergine => new("#262032", "#F5EFFB", "#C5B6D3", "#655276", "#E1BBFC"),
        OverlayTheme.LayoutDefault when layout == OverlayLayout.Eggplant => For(OverlayTheme.Aubergine, layout),
        _ => new("#1E2023", "#F1F1F0", "#BBBCBE", "#505258", "#EDC489")
    };
}
