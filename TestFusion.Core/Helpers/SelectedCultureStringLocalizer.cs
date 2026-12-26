using System.Globalization;
using Microsoft.Extensions.Localization;

namespace TestFusion.Core.Helpers;

public sealed class SelectedCultureStringLocalizer<T>(IStringLocalizer localizer, Func<CultureInfo> getCulture) : IStringLocalizer<T> {
    public LocalizedString this[string name] => InCulture(getCulture(), () => localizer[name]);

    public LocalizedString this[string name, params object[] arguments] => InCulture(getCulture(), () => localizer[name, arguments]);

    public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) => GetAllStrings(getCulture(), includeParentCultures);

    public IEnumerable<LocalizedString> GetAllStrings(CultureInfo culture, bool includeParentCultures) =>
        InCulture(culture, () => localizer.GetAllStrings(includeParentCultures).ToArray());

    private static TResult InCulture<TResult>(CultureInfo culture, Func<TResult> action) {
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUICulture = CultureInfo.CurrentUICulture;

        if (previousCulture.Equals(culture) && previousUICulture.Equals(culture)) { return action(); }

        try {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
            return action();
        } finally {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUICulture;
        }
    }
}
