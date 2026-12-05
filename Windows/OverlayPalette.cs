namespace SanctuaryTimers;

internal enum OverlayTheme { Charcoal, Ember, Night, LayoutDefault, Aubergine }
internal enum OverlayLayout { Classic, Eggplant }
internal enum OverlayDensity { Standard, Compact, Minimal }

internal sealed record OverlayPalette(string Surface, string Raised, string Text, string Muted, string Edge, string Accent)
{
    internal static OverlayPalette For(OverlayTheme theme, OverlayLayout layout) => theme switch
    {
        OverlayTheme.Ember => new("#241B1D", "#38272B", "#FFF0EA", "#D2B4AE", "#714851", "#FFAD90"),
        OverlayTheme.Night => new("#1B2331", "#263449", "#F0F5FF", "#B8C8DE", "#465E7D", "#ADCEFF"),
        OverlayTheme.Aubergine => new("#251F37", "#332A48", "#F6F0FC", "#C7B9D8", "#57456F", "#E6C4FF"),
        OverlayTheme.LayoutDefault when layout == OverlayLayout.Eggplant => For(OverlayTheme.Aubergine, layout),
        _ => new("#202126", "#2C2E36", "#F6F4F2", "#C4C2CA", "#51535F", "#F0C88F")
    };
}
