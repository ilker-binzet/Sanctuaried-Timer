using System;
using System.Globalization;
using System.Resources;

namespace SanctuaryTimers;

internal static class UiText
{
    private static readonly ResourceManager Strings = new("SanctuaryTimers.Strings", typeof(UiText).Assembly);
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr");

    // The feed and disk cache retain their source names. Translate only for display.
    internal static string? Region(string? name, bool turkish)
    {
        if (!turkish || name is null) return name;
        var normalized = name.Trim().Replace('_', ' ');
        if (normalized.Equals("Fractured Peaks", StringComparison.OrdinalIgnoreCase)) return Get("RegionFracturedPeaks", true);
        if (normalized.Equals("Dry Steppes", StringComparison.OrdinalIgnoreCase)) return Get("RegionDrySteppes", true);
        return name;
    }

    internal static string Get(string key, bool turkish = false) =>
        Strings.GetString(key, turkish ? Turkish : English) ?? key;
}
