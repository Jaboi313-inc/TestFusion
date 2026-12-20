using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;
using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Services.Services;

public class DebugOverviewService(ITestReportRepository repository, ISettingsService settingsService, ReportJsonService reportJson, IStringLocalizer<SharedResource> localizer, ILogger<DebugOverviewService> logger) {
    public async Task<DebugViewModel> GetOverviewAsync(string? id = null, bool missingOnly = false, bool notSeenOnly = false, string? logDirectory = null) {
        var testReports = await repository.GetReportsAsync(new TestReportFilter());

        var reports = testReports.Where(x => !x.Id.StartsWith("FAKE-", StringComparison.OrdinalIgnoreCase)).Select(x => x.Json).ToList();
        var settings = await settingsService.GetForEditAsync();

        var viewModel = new DebugViewModel {
            Diagnostics = settings.Diagnostics,
            TestReports = testReports,
            UniqueTests = BuildUniqueTestOverview(reports),
            DescriptionResources = BuildDescriptionResourceOverview(reports),
            MissingOnly = missingOnly,
            NotSeenOnly = notSeenOnly,
            JsonId = id?.Trim() ?? string.Empty,
            ShowDebugInformation = settings.ShowDebugInformation,
            NavigationPages = settings.NavigationPages
                .Where(page => page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase)
        };

        if (!string.IsNullOrWhiteSpace(viewModel.JsonId)) {
            await reportJson.LoadJsonViewerAsync(viewModel);
        }

        if (logDirectory != null) { viewModel.Logs = LoadLogs(logDirectory, 500); }
        return viewModel;
    }

    public List<DebugLogEntry> LoadLogs(string logDirectory, int maxEntries) => DebugLogService.LoadLogs(logDirectory, maxEntries, (ex, path) => logger.LogWarning(ex, "Failed to read log file {LogFile}", path));

    public async Task<List<DebugUniqueTestRow>> GetUniqueTestOverviewAsync() => BuildUniqueTestOverview(await repository.GetStoredJsonAsync());
    public List<DebugUniqueTestRow> BuildUniqueTestOverview(IEnumerable<string> reports) => TestOverviewService.BuildUniqueTestOverview(reports, localizer);
    public async Task<List<DebugDescriptionResourceRow>> GetDescriptionResourceOverviewAsync() => BuildDescriptionResourceOverview(await repository.GetStoredJsonAsync());
    public List<DebugDescriptionResourceRow> BuildDescriptionResourceOverview(IEnumerable<string> reports) => TestOverviewService.BuildDescriptionResourceOverview(reports, localizer, culture => logger.LogWarning("No description resources found for culture {Culture}", culture));

    public async Task<TestResultModel> CreateFakeTestReportAsync() {
        var reports = await repository.GetStoredJsonAsync();
        var report = SimulatedReportService.CreateFakeTestReport(reports);
        logger.LogInformation("Found {TestCount} unique tests across {ReportCount} stored reports", report.Tests.Count, reports.Count);
        return report;
    }
    public async Task<TestResultModel> GenerateTemporaryReportAsync(ITemporaryReportStore temporaryReports) {
        var report = await CreateFakeTestReportAsync();
        if (report.Tests.Count > 0) { temporaryReports.Save(report); }
        return report;
    }
}
