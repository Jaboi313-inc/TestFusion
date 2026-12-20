using Microsoft.Extensions.Logging;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.ViewModels;
using static TestFusion.Core.Helpers.JsonHelper;

namespace TestFusion.Services.Services;

public class ReportJsonService(IPlaywright playwright, JSONService jsonService, ITestReportRepository repository, ILogger<ReportJsonService> logger) {
    public Task<string> GetRawJsonAsync(string id) => playwright.GetDataForId(id);

    public async Task<string> GetProcessedJsonAsync(string id) {
        var rawJson = await GetRawJsonAsync(id);
        return jsonService.ConvertToJson(jsonService.ConvertToTestResultModel(rawJson), prettyJson: true, useUnicodeSymbols: false);
    }

    public async Task<string?> GetStoredJsonAsync(string id) => (await repository.GetByIdAsync(id))?.Json;

    public async Task LoadJsonViewerAsync(DebugViewModel viewModel) {
        var storedReport = viewModel.TestReports.FirstOrDefault(x => x.Id == viewModel.JsonId);

        if (storedReport != null) {
            viewModel.StoredJsonFound = true;
            viewModel.StoredJson = FormatJson(storedReport.Json);
        }

        if (viewModel.JsonId.StartsWith("FAKE-", StringComparison.OrdinalIgnoreCase)) {
            return;
        }

        try {
            var rawJson = await playwright.GetDataForId(viewModel.JsonId);
            var processedModel = jsonService.ConvertToTestResultModel(rawJson);
            var processedJson = jsonService.ConvertToJson(processedModel, prettyJson: true, useUnicodeSymbols: false);

            viewModel.RawJson = FormatJson(rawJson);
            viewModel.ProcessedJson = FormatJson(processedJson);

            if (storedReport != null) {
                viewModel.ProcessedMatchesStored = JsonEquals(processedJson, storedReport.Json);
            }
        }
        catch (Exception ex) {
            logger.LogError(ex, "Failed to load debug JSON for report {ReportId}", viewModel.JsonId);
            viewModel.JsonError = ex.Message;
        }
    }

}
