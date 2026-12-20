using static TestFusion.Core.Helpers.JsonHelper;
using TestFusion.Services.Services;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Web.Controllers;

public class DebugController : Controller {
    private readonly TestReportService _reports;
    private readonly ReportJsonService _reportJson;
    private readonly DebugOverviewService _overview;
    private readonly ISettingsService _settingsService;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<DebugController> _logger;

    public DebugController(TestReportService reports, ReportJsonService reportJson, DebugOverviewService overview, ISettingsService settingsService, IStringLocalizer<SharedResource> localizer, IWebHostEnvironment environment, ILogger<DebugController> logger) {
        _reports = reports;
        _reportJson = reportJson;
        _overview = overview;
        _settingsService = settingsService;
        _localizer = localizer;
        _environment = environment;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? id, bool missingOnly = false, bool notSeenOnly = false) {
        var viewModel = await _overview.GetOverviewAsync(id, missingOnly, notSeenOnly, GetLogDirectory());

        return View(viewModel);
    }

    [HttpGet]
    public async Task<IActionResult> GetUniqueTests() {
        var tests = await _overview.GetUniqueTestOverviewAsync();
        return Json(TestOverviewService.GetTestNames(tests));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadUniqueTests() {
        var tests = await _overview.GetUniqueTestOverviewAsync();
        return DownloadTestsJson(TestOverviewService.GetTestNames(tests), "unique-tests.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadTestDescriptions() {
        var tests = await _overview.GetUniqueTestOverviewAsync();
        return DownloadTestsJson(TestOverviewService.GetTestDescriptions(tests), "test-descriptions.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadTestDescriptionsPdf() {
        var tests = await _overview.GetUniqueTestOverviewAsync();
        var pdf = PDFService.GenerateTestDescriptions(tests, _localizer);
        var fileName = $"test-descriptions-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf";

        _logger.LogInformation("Generated test descriptions PDF containing {TestCount} tests", tests.Count);

        return File(pdf, "application/pdf", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> DownloadDescriptionResources() {
        var resources = await _overview.GetDescriptionResourceOverviewAsync();
        var data = TestOverviewService.CreateDescriptionResourcesExport(resources);
        _logger.LogInformation("Exported {ResourceCount} description resources as JSON", resources.Count);
        return DownloadTestsJson(data, "description-resources.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadDescriptionResourcesPdf() {
        var resources = await _overview.GetDescriptionResourceOverviewAsync();
        var pdf = PDFService.GenerateDescriptionResources(resources, _localizer);
        var fileName = $"description-resources-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf";

        _logger.LogInformation("Generated description resources PDF containing {ResourceCount} resources", resources.Count);
        return File(pdf, "application/pdf", fileName);
    }

    private FileContentResult DownloadTestsJson<T>(T data, string fileName) {
        var json = SerializeIndented(data);
        return File(json, "application/json", fileName);
    }

    [HttpGet]
    public async Task<IActionResult> PreviewFakeTestReport() {
        var report = await _overview.CreateFakeTestReportAsync();
        return Json(report);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateFakeTestReport([FromServices] ITemporaryReportStore temporaryReports) {
        var report = await _overview.GenerateTemporaryReportAsync(temporaryReports);

        if (report.Tests.Count == 0) {
            _logger.LogWarning("Fake test report could not be generated because no tests were found");
            TempData["DebugMessage"] = _localizer["DebugNoTestReports"].Value;
            return RedirectToAction(nameof(Index));
        }

        _logger.LogInformation("Generated temporary fake test report {ReportId} containing {TestCount} tests. Report expires after one hour", report.Id, report.Tests.Count);

        return RedirectToAction("Index", "Analysis", new { selectedIds = report.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateDebugSettings(DebugViewModel model) {
        var navigationPages = model.NavigationPages
            .Where(page => page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase);

        if (!ModelState.IsValid) {
            var viewModel = await _overview.GetOverviewAsync(logDirectory: GetLogDirectory());
            viewModel.ShowDebugInformation = model.ShowDebugInformation;
            viewModel.NavigationPages = navigationPages;
            viewModel.Diagnostics = model.Diagnostics;
            return View(nameof(Index), viewModel);
        }

        _logger.LogInformation("Debug settings update requested");

        await _settingsService.UpdateDebugAsync(model.ShowDebugInformation, navigationPages, model.Diagnostics);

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

        var deletedCount = await _reports.DeleteAsync(selectedIds);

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

        var deletedCount = await _reports.DeleteAllAsync();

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

        var rawJson = await _reportJson.GetRawJsonAsync(id);
        var bytes = Encoding.UTF8.GetBytes(rawJson);

        return File(bytes, "application/json", $"raw_{id}.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadProcessedJson(string id) {
        if (string.IsNullOrWhiteSpace(id)) {
            return BadRequest(_localizer["DebugIdRequired"].Value + _localizer["SymbolDot"].Value);
        }

        _logger.LogInformation("Processed JSON download requested for report {ReportId}", id);

        var processedJson = await _reportJson.GetProcessedJsonAsync(id);
        var bytes = Encoding.UTF8.GetBytes(processedJson);

        return File(bytes, "application/json", $"processed_{id}.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadStoredJson(string id) {
        if (string.IsNullOrWhiteSpace(id)) {
            return BadRequest(_localizer["DebugIdRequired"].Value + _localizer["SymbolDot"].Value);
        }

        _logger.LogInformation("Stored JSON download requested for report {ReportId}", id);

        var storedJson = await _reportJson.GetStoredJsonAsync(id);

        if (storedJson == null) {
            return NotFound(_localizer["DebugStoredJsonNotFound", id].Value + _localizer["SymbolDot"].Value);
        }

        var bytes = Encoding.UTF8.GetBytes(storedJson);

        return File(bytes, "application/json", $"stored_{id}.json");
    }

    [HttpGet]
    public IActionResult ExportLogs(string format = "txt", string? application = null, string? category = null, string? level = null, string? search = null) {
        var logs = DebugLogService.FilterLogs(_overview.LoadLogs(GetLogDirectory(), 5000), application, category, level, search);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");

        if (format.Equals("json", StringComparison.OrdinalIgnoreCase)) {
            return File(Encoding.UTF8.GetBytes(DebugLogService.ExportJson(logs)), "application/json", $"testfusion-logs-{timestamp}.json");
        }

        return File(Encoding.UTF8.GetBytes(DebugLogService.ExportText(logs)), "text/plain", $"testfusion-logs-{timestamp}.txt");
    }

    private string GetLogDirectory() {
        var parentDirectory = Directory.GetParent(_environment.ContentRootPath)?.FullName ?? _environment.ContentRootPath;
        return Path.Combine(parentDirectory, "logs");
    }

}
