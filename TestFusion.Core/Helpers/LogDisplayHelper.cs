using Microsoft.Extensions.Localization;

namespace TestFusion.Core.Helpers;

public static class LogDisplayHelper {
    public static string GetLogCategoryLabel(string category, IStringLocalizer<SharedResource> localizer) {
        return category switch {
            "Analysis" => localizer["DebugLogCategoryAnalysis"],
            "Settings" => localizer["DebugLogCategorySettings"],
            "Synchronization" => localizer["DebugLogCategorySynchronization"],
            "CarbonX" => localizer["DebugLogCategoryCarbonX"],
            "Navigation" => localizer["DebugLogCategoryNavigation"],
            "Debug" => localizer["DebugLogCategoryDebug"],
            "Maintenance" => localizer["DebugLogCategoryMaintenance"],
            "Database" => localizer["DebugLogCategoryDatabase"],
            "System" => localizer["DebugLogCategorySystem"],
            _ => localizer["DebugLogCategoryApplication"]
        };
    }

    public static string GetLogLevelLabel(string level, IStringLocalizer<SharedResource> localizer) {
        return level.ToLowerInvariant() switch {
            "information" => localizer["DebugLogInformation"],
            "warning" => localizer["DebugLogWarning"],
            "error" or "fatal" => localizer["DebugLogError"],
            "debug" or "verbose" => localizer["DebugLogDebug"],
            _ => level
        };
    }
}
