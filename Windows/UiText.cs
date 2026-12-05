using System.Globalization;
using System.Resources;

namespace SanctuaryTimers;

internal static class UiText
{
    private static readonly ResourceManager Strings = new("SanctuaryTimers.Strings", typeof(UiText).Assembly);
    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en");
    private static readonly CultureInfo Turkish = CultureInfo.GetCultureInfo("tr");

    internal static string Get(string key, bool turkish = false) =>
        Strings.GetString(key, turkish ? Turkish : English) ?? key;
}
