using System.ComponentModel.DataAnnotations;
using TestFusion.Core.Enums;

namespace TestFusion.Core.Models;

public class SettingsViewModel {
    public WorkerSettings Worker { get; set; } = new();
    public DiagnosticsSettings Diagnostics { get; set; } = new();
    public bool ShowDebugInformation { get; set; }
    public bool GroupTestsByBaseName { get; set; }
    public bool ShowFullySkippedTests { get; set; }
    public bool ShowTestDescriptions { get; set; }
    public bool AnalysisValidationEnabled { get; set; }
    public AnalysisValidationDisplayModeEnum AnalysisValidationDisplayMode { get; set; }
    public AnalysisResultIndicatorModeEnum AnalysisResultIndicatorMode { get; set; }
    public bool MatchCustomerName { get; set; }
    public bool MatchCustomerPhone { get; set; }
    public bool MatchCustomerMail { get; set; }
    public bool MatchCustomerNotes { get; set; }
    public PdfLayoutModeEnum PdfDefaultLayoutMode { get; set; }

    [Range(
        ApplicationSettings.MinPdfInjectorsPerPage,
        ApplicationSettings.MaxPdfInjectorsPerPage,
        ErrorMessage = "SettingsPdfMaxInjectorsPerPageRangeError")]
    public int PdfMaxInjectorsPerPage { get; set; }

    public int SamePartNumberGroupGapValue { get; set; } = 7;
    public TestSelectionTimeUnit SamePartNumberGroupGapUnit { get; set; } = TestSelectionTimeUnit.Days;
    public InjectorOverviewSettings InjectorOverview { get; set; } = new();
    public ResultLimitSettings ResultLimitSettings { get; set; } = ResultLimitSettings.CreateDefault();
    public int CurrentTestReportCount { get; set; }
    public Dictionary<string, PageNavigationSettings> NavigationPages { get; set; } = [];
    public string? CarbonXEmail { get; set; }
    public bool HasCarbonXPassword { get; set; }
    public string? NewCarbonXPassword { get; set; }
    public string? ReturnUrl { get; set; }
}
