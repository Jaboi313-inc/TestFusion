using System.Text.Json;
using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public static class NavigationSettingsHelper {
    private static readonly JsonSerializerOptions NavigationJsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static Dictionary<string, PageNavigationSettings> GetNavigationPages(ApplicationSettings settings) {
        var defaults = PageNavigationDefaults.Create();
        if (string.IsNullOrWhiteSpace(settings.PageNavigationSettingsJson)) {
            return defaults;
        }

        try {
            var stored = JsonSerializer.Deserialize<Dictionary<string, PageNavigationSettings>>(settings.PageNavigationSettingsJson, NavigationJsonOptions);
            if (stored == null) {
                return defaults;
            }

            var result = new Dictionary<string, PageNavigationSettings>(stored, StringComparer.OrdinalIgnoreCase);
            foreach (var page in defaults) {
                if (!result.ContainsKey(page.Key)) {
                    result[page.Key] = page.Value;
                }
            }

            return result;
        }
        catch (JsonException) {
            return defaults;
        }
    }

    public static PageNavigationSettings CopyNavigationSettings(PageNavigationSettings settings) {
        return new PageNavigationSettings { ShowBackToLeft = settings.ShowBackToLeft, ShowBackToTop = settings.ShowBackToTop, ShowBackToStart = settings.ShowBackToStart };
    }

    public static string SerializeNavigationPages(Dictionary<string, PageNavigationSettings> navigationPages) {
        return JsonSerializer.Serialize(navigationPages, NavigationJsonOptions);
    }
}
