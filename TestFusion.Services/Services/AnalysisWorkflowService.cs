using System.Text.Json;
using Microsoft.Extensions.Logging;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;

namespace TestFusion.Services.Services;

public class AnalysisWorkflowService(ITestReportRepository repository, ISettingsService settingsService, ILogger<AnalysisWorkflowService> logger, ITemporaryReportStore? defaultTemporaryReports = null) {
    public async Task<(GeneratedModel? Model, bool MissingReports)> BuildGeneratedModelAsync(List<string> selectedIds, ITemporaryReportStore? temporaryReports = null) {
        temporaryReports ??= defaultTemporaryReports;
        var databaseIds = selectedIds.Where(id => !SimulatedReportService.IsFakeReportId(id)).Distinct().ToList();
        var fakeIds = selectedIds.Where(SimulatedReportService.IsFakeReportId).Distinct().ToList();

        var injectors = new List<TestResultViewModel>();
        var foundIds = new HashSet<string>();

        if (databaseIds.Count > 0) {
            var reports = await repository.GetByIdsAsync(databaseIds);

            foreach (var report in reports) {
                var data = JsonSerializer.Deserialize<TestResultModel>(report.Json);

                if (data == null) {
                    continue;
                }

                injectors.Add(new TestResultViewModel { Data = data });
                foundIds.Add(report.Id);
            }
        }

        foreach (var id in fakeIds) {
            if (temporaryReports?.Find(id) is { } report) {
                injectors.Add(new TestResultViewModel { Data = report });
                foundIds.Add(id);
            }
            else {
                logger.LogWarning("Temporary fake test report {ReportId} was not found or has expired", id);
            }
        }

        var missingIds = selectedIds.Where(id => !foundIds.Contains(id)).Distinct().ToList();

        if (missingIds.Count > 0) {
            logger.LogWarning("Only {FoundCount} of {RequestedCount} selected reports were found. Missing IDs: {MissingIds}", foundIds.Count, selectedIds.Distinct().Count(), string.Join(", ", missingIds));
        }

        if (injectors.Count == 0 || missingIds.Any(SimulatedReportService.IsFakeReportId)) {
            return (null, true);
        }

        if (!AnalysisService.HaveSamePartNumber(injectors)) { return (null, false); }

        var settings = await settingsService.GetAsync();
        return (AnalysisService.BuildGeneratedModel(injectors, selectedIds, settings), false);
    }


}
