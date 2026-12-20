using System.ComponentModel.DataAnnotations.Schema;
using TestFusion.Core.Enums;

namespace TestFusion.Core.Models;

public class ApplicationSettings {
    public const int MinPdfInjectorsPerPage = 1;
    public const int MaxPdfInjectorsPerPage = 10;
    public const int DefaultPdfMaxInjectorsPerPage = 8;
    public const int DefaultSamePartNumberGroupGapMinutes = TestSelectionWindow.DefaultMinutes;

    private const bool DefaultShowDebugInformation = false;
    private const bool DefaultGroupTestsByBaseName = true;
    private const bool DefaultShowFullySkippedTests = true;
    private const bool DefaultShowTestDescriptions = true;
    private const bool DefaultAnalysisValidationEnabled = true;
    private const AnalysisValidationDisplayModeEnum DefaultAnalysisValidationDisplayMode = AnalysisValidationDisplayModeEnum.OnlyWhenInvalid;
    private const AnalysisResultIndicatorModeEnum DefaultAnalysisResultIndicatorMode = AnalysisResultIndicatorModeEnum.ColorBlocks;
    private const bool DefaultMatchCustomerName = true;
    private const bool DefaultMatchCustomerPhone = true;
    private const bool DefaultMatchCustomerMail = true;
    private const bool DefaultMatchCustomerNotes = true;
    private const PdfLayoutModeEnum DefaultPdfLayoutMode = PdfLayoutModeEnum.KeepTestTogether;

    public ApplicationSettings() { ResetToDefaults(); }

    public int Id { get; set; }
    public bool WorkerEnabled { get; set; } = true;
    public int DataFetchingIntervalMinutes { get; set; } = WorkerSettings.DefaultIntervalMinutes;
    public int ManualMaxReportsPerSync { get; set; } = WorkerSettings.DefaultMaxReportsPerSync;
    public int AutomaticMaxReportsPerSync { get; set; } = WorkerSettings.DefaultMaxReportsPerSync;
    public int WorkerHeartbeatSeconds { get; set; } = 1;
    public int LogRetentionDays { get; set; } = 30;
    public int SlowRequestMs { get; set; } = 2000;
    public int SlowAnalysisMs { get; set; } = 2000;
    public int SlowPdfGenerationMs { get; set; } = 3000;
    public int SlowCarbonXMs { get; set; } = 6000;
    public int SlowSynchronizationMs { get; set; } = 10000;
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
    public int PdfMaxInjectorsPerPage { get; set; }
    public int SamePartNumberGroupGapMinutes { get; set; }

    [Column(TypeName = "jsonb")]
    public string? PageNavigationSettingsJson { get; set; }

    [Column(TypeName = "jsonb")]
    public string? ResultLimitSettingsJson { get; set; }

    [Column(TypeName = "jsonb")]
    public string? InjectorOverviewSettingsJson { get; set; }

    public string? CarbonXEmailEncrypted { get; set; }
    public string? CarbonXPasswordEncrypted { get; set; }

    public void ResetToDefaults() {
        // Preserve operational settings, including a paused Worker, during a general reset.
        ShowDebugInformation = DefaultShowDebugInformation;
        GroupTestsByBaseName = DefaultGroupTestsByBaseName;
        ShowFullySkippedTests = DefaultShowFullySkippedTests;
        ShowTestDescriptions = DefaultShowTestDescriptions;
        AnalysisValidationEnabled = DefaultAnalysisValidationEnabled;
        AnalysisValidationDisplayMode = DefaultAnalysisValidationDisplayMode;
        AnalysisResultIndicatorMode = DefaultAnalysisResultIndicatorMode;
        MatchCustomerName = DefaultMatchCustomerName;
        MatchCustomerPhone = DefaultMatchCustomerPhone;
        MatchCustomerMail = DefaultMatchCustomerMail;
        MatchCustomerNotes = DefaultMatchCustomerNotes;
        PdfDefaultLayoutMode = DefaultPdfLayoutMode;
        PdfMaxInjectorsPerPage = DefaultPdfMaxInjectorsPerPage;
        SamePartNumberGroupGapMinutes = DefaultSamePartNumberGroupGapMinutes;
        PageNavigationSettingsJson = null;
        InjectorOverviewSettingsJson = null;
        ResultLimitSettingsJson = ResultLimitSettings.ToJson(ResultLimitSettings.CreateDefault());
    }
}