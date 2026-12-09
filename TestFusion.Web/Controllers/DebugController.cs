using static TestFusion.Core.Helpers.JsonHelper;
using TestFusion.Core.Models;
using TestFusion.Services.Services;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.TestResult;
using TestFusion.Data;
using TestFusion.Web.Models;
using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Web.Controllers;

public class DebugController : Controller {
    private readonly AppDbContext _db;
    private readonly IPlaywright _playwrightService;
    private readonly JSONService _jsonService;
    private readonly ISettingsService _settingsService;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DebugController> _logger;

    public DebugController(AppDbContext db, IPlaywright playwrightService, JSONService jsonService, ISettingsService settingsService, IStringLocalizer<SharedResource> localizer, IWebHostEnvironment environment, ILogger<DebugController> logger) {
        _db = db;
        _playwrightService = playwrightService;
        _jsonService = jsonService;
        _settingsService = settingsService;
        _localizer = localizer;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? id, bool missingOnly = false, bool notSeenOnly = false) {
        var testReports = await _db.TestReports
            .AsNoTracking()
            .OrderByDescending(x => x.TimeOffTesting)
            .ToListAsync();

        var settings = await _settingsService.GetForEditAsync();

        var viewModel = new DebugViewModel {
            TestReports = testReports,
            UniqueTests = BuildUniqueTestOverview(testReports.Where(x => !x.Id.StartsWith("FAKE-", StringComparison.OrdinalIgnoreCase)).Select(x => x.Json)),
            DescriptionResources = BuildDescriptionResourceOverview(),
            MissingOnly = missingOnly,
            NotSeenOnly = notSeenOnly,
            JsonId = id?.Trim() ?? string.Empty,
            ShowDebugInformation = settings.ShowDebugInformation,
            NavigationPages = settings.NavigationPages
                .Where(page => page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase)
        };

        if (!string.IsNullOrWhiteSpace(viewModel.JsonId)) {
            await LoadJsonViewer(viewModel);
        }

        viewModel.Logs = LoadLogs(500);

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> GetUniqueTests() {
        var tests = await GetUniqueTestOverviewAsync();
        return Json(TestOverviewService.GetTestNames(tests));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadUniqueTests() {
        var tests = await GetUniqueTestOverviewAsync();
        return DownloadTestsJson(TestOverviewService.GetTestNames(tests), "unique-tests.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadTestDescriptions() {
        var tests = await GetUniqueTestOverviewAsync();
        return DownloadTestsJson(TestOverviewService.GetTestDescriptions(tests), "test-descriptions.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadTestDescriptionsPdf() {
        var tests = await GetUniqueTestOverviewAsync();
        var pdf = PDFService.GenerateTestDescriptions(tests, _localizer);
        var fileName = $"test-descriptions-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf";

        _logger.LogInformation("Generated test descriptions PDF containing {TestCount} tests", tests.Count);

        return File(pdf, "application/pdf", fileName);
    }

    [HttpGet]
    public IActionResult DownloadDescriptionResources() {
        var resources = BuildDescriptionResourceOverview();
        var data = TestOverviewService.CreateDescriptionResourcesExport(resources);
        _logger.LogInformation("Exported {ResourceCount} description resources as JSON", resources.Count);
        return DownloadTestsJson(data, "description-resources.json");
    }

    [HttpGet]
    public IActionResult DownloadDescriptionResourcesPdf() {
        var resources = BuildDescriptionResourceOverview();
        var pdf = PDFService.GenerateDescriptionResources(resources, _localizer);
        var fileName = $"description-resources-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf";

        _logger.LogInformation("Generated description resources PDF containing {ResourceCount} resources", resources.Count);
        return File(pdf, "application/pdf", fileName);
    }

    private FileContentResult DownloadTestsJson<T>(T data, string fileName) {
        var json = SerializeIndented(data);
        return File(json, "application/json", fileName);
    }

    private async Task<List<DebugUniqueTestRow>> GetUniqueTestOverviewAsync() {
        var reports = await _db.TestReports
            .AsNoTracking()
            .Where(x => !x.Id.StartsWith("FAKE-"))
            .Select(x => x.Json)
            .ToListAsync();

        return BuildUniqueTestOverview(reports);
    }

    private List<DebugUniqueTestRow> BuildUniqueTestOverview(IEnumerable<string> reports) {
        return TestOverviewService.BuildUniqueTestOverview(reports, _localizer);
    }

    private List<DebugDescriptionResourceRow> BuildDescriptionResourceOverview() {
        return TestOverviewService.BuildDescriptionResourceOverview(_localizer, culture => _logger.LogWarning("No description resources found for culture {Culture}", culture));
    }

    [HttpGet]
    public async Task<IActionResult> PreviewFakeTestReport() {
        var report = await CreateFakeTestReportAsync();
        return Json(report);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateFakeTestReport([FromServices] IMemoryCache memoryCache) {
        var report = await CreateFakeTestReportAsync();

        if (report.Tests.Count == 0) {
            _logger.LogWarning("Fake test report could not be generated because no tests were found");
            TempData["DebugMessage"] = _localizer["DebugNoTestReports"].Value;
            return RedirectToAction(nameof(Index));
        }

        memoryCache.Set(report.Id, report, TimeSpan.FromHours(1));

        _logger.LogInformation("Generated temporary fake test report {ReportId} containing {TestCount} tests. Report expires after one hour", report.Id, report.Tests.Count);

        return RedirectToAction("Index", "Analysis", new { selectedIds = report.Id });
    }

    private async Task<TestResultModel> CreateFakeTestReportAsync() {
        var reports = await _db.TestReports
            .AsNoTracking()
            .Where(x => !x.Id.StartsWith("FAKE-"))
            .Select(x => x.Json)
            .ToListAsync();

        var report = SimulatedReportService.CreateFakeTestReport(reports);
        _logger.LogInformation("Found {TestCount} unique tests across {ReportCount} stored reports", report.Tests.Count, reports.Count);
        return report;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDebugSettings(DebugViewModel model) {
        var navigationPages = model.NavigationPages
            .Where(page => page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase);

        _logger.LogInformation("Debug settings update requested");

        await _settingsService.UpdateDebugAsync(model.ShowDebugInformation, navigationPages);

        TempData["DebugMessage"] = _localizer["DebugSettingsSaved"].Value + _localizer["SymbolDot"].Value;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSelectedTestReports(List<string> selectedIds) {
        if (selectedIds.Count == 0) {
            _logger.LogWarning("Delete selected reports requested without selected report IDs");
            TempData["DebugMessage"] = _localizer["DebugNoRowsSelected"].Value + _localizer["SymbolDot"].Value;
            return RedirectToAction(nameof(Index));
        }

        _logger.LogInformation("Deleting selected reports: {ReportIds}", string.Join(", ", selectedIds));

        var deletedCount = await _db.TestReports
            .Where(x => selectedIds.Contains(x.Id))
            .ExecuteDeleteAsync();

        _logger.LogInformation("Deleted {Count} selected reports", deletedCount);

        TempData["DebugMessage"] = _localizer["DebugSelectedRowsDeleted", deletedCount].Value + _localizer["SymbolDot"].Value;

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearTestReports(bool confirmed) {
        if (!confirmed) {
            _logger.LogWarning("Delete all reports rejected because confirmation was missing");
            return BadRequest(_localizer["DebugConfirmationRequired"].Value + _localizer["SymbolDot"].Value);
        }

        _logger.LogWarning("Deleting all test reports from debug page");

        var deletedCount = await _db.TestReports.ExecuteDeleteAsync();

        _logger.LogInformation("Deleted all test reports. Deleted count: {Count}", deletedCount);

        TempData["DebugMessage"] = _localizer["DebugAllRowsDeleted", deletedCount, _localizer["SymbolDot"].Value].Value + _localizer["SymbolDot"].Value;

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadRawJson(string id) {
        if (string.IsNullOrWhiteSpace(id)) {
            return BadRequest(_localizer["DebugIdRequired"].Value + _localizer["SymbolDot"].Value);
        }

        _logger.LogInformation("Raw JSON download requested for report {ReportId}", id);

        var rawJson = await _playwrightService.GetDataForId(id);
        var bytes = Encoding.UTF8.GetBytes(rawJson);

        return File(bytes, "application/json", $"raw_{id}.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadProcessedJson(string id) {
        if (string.IsNullOrWhiteSpace(id)) {
            return BadRequest(_localizer["DebugIdRequired"].Value + _localizer["SymbolDot"].Value);
        }

        _logger.LogInformation("Processed JSON download requested for report {ReportId}", id);

        var rawJson = await _playwrightService.GetDataForId(id);
        var model = _jsonService.ConvertToTestResultModel(rawJson);
        var processedJson = _jsonService.ConvertToJson(model, prettyJson: true, useUnicodeSymbols: false);
        var bytes = Encoding.UTF8.GetBytes(processedJson);

        return File(bytes, "application/json", $"processed_{id}.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadStoredJson(string id) {
        if (string.IsNullOrWhiteSpace(id)) {
            return BadRequest(_localizer["DebugIdRequired"].Value + _localizer["SymbolDot"].Value);
        }

        _logger.LogInformation("Stored JSON download requested for report {ReportId}", id);

        var testReport = await _db.TestReports
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == id);

        if (testReport == null) {
            return NotFound(_localizer["DebugStoredJsonNotFound", id].Value + _localizer["SymbolDot"].Value);
        }

        var bytes = Encoding.UTF8.GetBytes(testReport.Json);

        return File(bytes, "application/json", $"stored_{id}.json");
    }

    [HttpGet]
    public IActionResult ExportLogs(string format = "txt", string? application = null, string? category = null, string? level = null, string? search = null) {
        var logs = DebugLogService.FilterLogs(LoadLogs(5000), application, category, level, search);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");

        if (format.Equals("json", StringComparison.OrdinalIgnoreCase)) {
            return File(Encoding.UTF8.GetBytes(DebugLogService.ExportJson(logs)), "application/json", $"testfusion-logs-{timestamp}.json");
        }

        return File(Encoding.UTF8.GetBytes(DebugLogService.ExportText(logs)), "text/plain", $"testfusion-logs-{timestamp}.txt");
    }

    private List<DebugLogEntry> LoadLogs(int maxEntries) {
        return DebugLogService.LoadLogs(GetLogDirectory(), maxEntries, (ex, path) => _logger.LogWarning(ex, "Failed to read log file {LogFile}", path));
    }

    private async Task LoadJsonViewer(DebugViewModel viewModel) {
        var storedReport = viewModel.TestReports.FirstOrDefault(x => x.Id == viewModel.JsonId);

        if (storedReport != null) {
            viewModel.StoredJsonFound = true;
            viewModel.StoredJson = FormatJson(storedReport.Json);
        }

        if (viewModel.JsonId.StartsWith("FAKE-", StringComparison.OrdinalIgnoreCase)) {
            return;
        }

        try {
            var rawJson = await _playwrightService.GetDataForId(viewModel.JsonId);
            var processedModel = _jsonService.ConvertToTestResultModel(rawJson);
            var processedJson = _jsonService.ConvertToJson(processedModel, prettyJson: true, useUnicodeSymbols: false);

            viewModel.RawJson = FormatJson(rawJson);
            viewModel.ProcessedJson = FormatJson(processedJson);

            if (storedReport != null) {
                viewModel.ProcessedMatchesStored = JsonEquals(processedJson, storedReport.Json);
            }
        }
        catch (Exception ex) {
            _logger.LogError(ex, "Failed to load debug JSON for report {ReportId}", viewModel.JsonId);
            viewModel.JsonError = ex.Message;
        }
    }

    private string GetLogDirectory() {
        var parentDirectory = Directory.GetParent(_environment.ContentRootPath)?.FullName ?? _environment.ContentRootPath;
        return Path.Combine(parentDirectory, "logs");
    }

}
