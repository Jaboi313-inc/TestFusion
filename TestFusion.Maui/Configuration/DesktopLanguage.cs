using System.Globalization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;

namespace TestFusion.Maui.Configuration;

internal static class DesktopLanguage {
    private const string PreferenceKey = "TestFusion.Language";

    public static IReadOnlyList<LanguageOption> Options { get; } = (LanguageOption[])[
        new("nl-NL", "NL"),
        new("en-US", "EN")
    ];

    public static string Current { get; private set; } = "nl-NL";
    public static CultureInfo Culture => CultureInfo.GetCultureInfo(Current);

    public static void Initialize(ILogger logger) {
        var fallback = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "nl" ? "nl-NL" : "en-US";
        var culture = fallback;

        try {
            var stored = Preferences.Default.Get(PreferenceKey, fallback);
            if (IsSupported(stored)) { culture = stored; }
        } catch (Exception exception) {
            logger.LogWarning(exception, "Failed to read the desktop language preference");
        }

        Apply(culture);
    }

    public static bool IsSupported(string culture) => Options.Any(option => option.Culture == culture);

    public static void Save(string culture) => Preferences.Default.Set(PreferenceKey, culture);

    public static void Apply(string name) {
        if (!IsSupported(name)) { throw new ArgumentOutOfRangeException(nameof(name)); }

        var culture = CultureInfo.GetCultureInfo(name);
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Current = name;
        ApplyCurrentCulture();
    }

    public static void ApplyCurrentCulture() {
        var culture = Culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    internal sealed record LanguageOption(string Culture, string Label);
}
