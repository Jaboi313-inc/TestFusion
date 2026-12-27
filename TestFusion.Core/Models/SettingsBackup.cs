using TestFusion.Core.Enums;

namespace TestFusion.Core.Models;

public sealed class SettingsBackup {
    public const int CurrentVersion = 1;

    public int Version { get; init; } = CurrentVersion;
    public required WorkerSettings Worker { get; init; }
    public required DiagnosticsSettings Diagnostics { get; init; }
    public required bool ShowDebugInformation { get; init; }
    public required bool GroupTestsByBaseName { get; init; }
    public required bool ShowFullySkippedTests { get; init; }
    public required bool ShowTestDescriptions { get; init; }
    public required bool AnalysisValidationEnabled { get; init; }
    public required AnalysisValidationDisplayModeEnum AnalysisValidationDisplayMode { get; init; }
    public required AnalysisResultIndicatorModeEnum AnalysisResultIndicatorMode { get; init; }
    public required bool MatchCustomerName { get; init; }
    public required bool MatchCustomerPhone { get; init; }
    public required bool MatchCustomerMail { get; init; }
    public required bool MatchCustomerNotes { get; init; }
    public required PdfLayoutModeEnum PdfDefaultLayoutMode { get; init; }
    public required int PdfMaxInjectorsPerPage { get; init; }
    public required int SamePartNumberGroupGapMinutes { get; init; }
    public required InjectorOverviewSettings InjectorOverview { get; init; }
    public required ResultLimitSettings ResultLimitSettings { get; init; }
    public required Dictionary<string, PageNavigationSettings> NavigationPages { get; init; }
}

public sealed class SettingsBackupException(string resourceKey) : Exception(resourceKey) {
    public string ResourceKey { get; } = resourceKey;
}
