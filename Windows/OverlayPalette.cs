namespace SanctuaryTimers;

internal enum OverlayTheme { Charcoal, Ember, Night }

internal sealed record OverlayPalette(string Surface, string Text, string Muted, string Edge, string Accent)
{
    internal static OverlayPalette For(OverlayTheme theme) => theme switch
    {
        OverlayTheme.Ember => new("#261B17", "#F9EEE4", "#C6AA99", "#715044", "#FFA37D"),
        OverlayTheme.Night => new("#1B2432", "#EDF2FA", "#B0BED1", "#4D6079", "#A2C9FF"),
        _ => new("#1E2023", "#F1F1F0", "#BBBCBE", "#505258", "#EDC489")
    };
}
