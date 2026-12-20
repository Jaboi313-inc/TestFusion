using TestFusion.Core.Models;
using static TestFusion.Core.Helpers.NavigationSettingsHelper;

namespace TestFusion.Core.Helpers;

public static class SettingsMapper {
    public static SettingsViewModel ToEditModel(ApplicationSettings settings, int currentTestReportCount, string? carbonXEmail) {
        var selectionWindow = TestSelectionWindow.ToDisplay(settings.SamePartNumberGroupGapMinutes);
        return new SettingsViewModel {
            Worker = new WorkerSettings { Enabled = settings.WorkerEnabled, IntervalMinutes = settings.DataFetchingIntervalMinutes, ManualMaxReportsPerSync = settings.ManualMaxReportsPerSync, AutomaticMaxReportsPerSync = settings.AutomaticMaxReportsPerSync },
            Diagnostics = ToDiagnosticsSettings(settings),
            ShowDebugInformation = settings.ShowDebugInformation,
            GroupTestsByBaseName = settings.GroupTestsByBaseName,
            ShowFullySkippedTests = settings.ShowFullySkippedTests,
            ShowTestDescriptions = settings.ShowTestDescriptions,
            AnalysisValidationEnabled = settings.AnalysisValidationEnabled,
            AnalysisValidationDisplayMode = settings.AnalysisValidationDisplayMode,
            AnalysisResultIndicatorMode = settings.AnalysisResultIndicatorMode,
            MatchCustomerName = settings.MatchCustomerName,
            MatchCustomerPhone = settings.MatchCustomerPhone,
            MatchCustomerMail = settings.MatchCustomerMail,
            MatchCustomerNotes = settings.MatchCustomerNotes,
            PdfDefaultLayoutMode = settings.PdfDefaultLayoutMode,
            PdfMaxInjectorsPerPage = settings.PdfMaxInjectorsPerPage,
            SamePartNumberGroupGapValue = selectionWindow.Value,
            SamePartNumberGroupGapUnit = selectionWindow.Unit,
            NavigationPages = GetNavigationPages(settings),
            InjectorOverview = InjectorOverviewSettings.FromJson(settings.InjectorOverviewSettingsJson),
            ResultLimitSettings = ResultLimitSettings.FromJson(settings.ResultLimitSettingsJson),
            CurrentTestReportCount = currentTestReportCount,
            CarbonXEmail = carbonXEmail,
            HasCarbonXPassword = !string.IsNullOrWhiteSpace(settings.CarbonXPasswordEncrypted)
        };
    }

    public static DiagnosticsSettings ToDiagnosticsSettings(ApplicationSettings settings) {
        return new DiagnosticsSettings {
            HeartbeatSeconds = settings.WorkerHeartbeatSeconds,
            RetentionDays = settings.LogRetentionDays,
            RequestMs = settings.SlowRequestMs,
            AnalysisMs = settings.SlowAnalysisMs,
            PdfGenerationMs = settings.SlowPdfGenerationMs,
            CarbonXMs = settings.SlowCarbonXMs,
            SynchronizationMs = settings.SlowSynchronizationMs
        };
    }

    public static void ApplyGeneralSettings(ApplicationSettings settings, SettingsViewModel model, int selectionWindowMinutes) {
        settings.WorkerEnabled = model.Worker.Enabled;
        if (model.Worker.Enabled) {
            settings.DataFetchingIntervalMinutes = model.Worker.IntervalMinutes;
            settings.AutomaticMaxReportsPerSync = model.Worker.AutomaticMaxReportsPerSync;
        }
        settings.ManualMaxReportsPerSync = model.Worker.ManualMaxReportsPerSync;
        settings.GroupTestsByBaseName = model.GroupTestsByBaseName;
        settings.ShowFullySkippedTests = model.ShowFullySkippedTests;
        settings.ShowTestDescriptions = model.ShowTestDescriptions;
        settings.AnalysisValidationEnabled = model.AnalysisValidationEnabled;
        settings.AnalysisValidationDisplayMode = model.AnalysisValidationDisplayMode;
        settings.AnalysisResultIndicatorMode = model.AnalysisResultIndicatorMode;
        settings.MatchCustomerName = model.MatchCustomerName;
        settings.MatchCustomerPhone = model.MatchCustomerPhone;
        settings.MatchCustomerMail = model.MatchCustomerMail;
        settings.MatchCustomerNotes = model.MatchCustomerNotes;
        settings.PdfDefaultLayoutMode = model.PdfDefaultLayoutMode;
        settings.PdfMaxInjectorsPerPage = model.PdfMaxInjectorsPerPage;
        settings.SamePartNumberGroupGapMinutes = selectionWindowMinutes;
        settings.InjectorOverviewSettingsJson = model.InjectorOverview.ToJson();
    }
}
