using TestFusion.Services.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Text.Json;
using TestFusion.Core;
using TestFusion.Core.Enums;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.TestResult;
using TestFusion.Core.Models;
using TestFusion.Data;
using TestFusion.Services.Models;

namespace TestFusion.Web.Controllers;

public class AnalysisController : Controller {
    private readonly AppDbContext _db;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ITimeZoneService _timeZoneService;
    private readonly ISettingsService _settingsService;
    private readonly ILogger<AnalysisController> _logger;
    private readonly LoggingSettings _loggingSettings;

    public AnalysisController(AppDbContext db, IStringLocalizer<SharedResource> localizer, ITimeZoneService timeZoneService, ISettingsService settingsService, ILogger<AnalysisController> logger, IOptions<LoggingSettings> loggingSettings) {
        _db = db;
        _localizer = localizer;
        _timeZoneService = timeZoneService;
        _settingsService = settingsService;
        _logger = logger;
        _loggingSettings = loggingSettings.Value;
    }

    [HttpPost]
    public IActionResult Generate(List<string> selectedIds) {
        if (selectedIds == null || selectedIds.Count == 0) {
            _logger.LogWarning("Analysis start rejected because no injectors were selected");
            return RedirectToAction("Index", "Home");
        }

        _logger.LogInformation("Analysis started with {Count} injectors: {InjectorIds}", selectedIds.Count, string.Join(", ", selectedIds));

        return RedirectToAction(nameof(Index), new { selectedIds });
    }

    [HttpGet]
    public async Task<IActionResult> Index(List<string> selectedIds, [FromServices] IMemoryCache? memoryCache = null) {
        if (selectedIds == null || selectedIds.Count == 0) {
            _logger.LogWarning("Analysis page requested without selected injectors");
            return RedirectToAction("Index", "Home");
        }

        var stopwatch = Stopwatch.StartNew();
        var (model, missingReports) = await BuildGeneratedModel(selectedIds, memoryCache);

        stopwatch.Stop();

        if (missingReports) {
            _logger.LogWarning("Analysis rejected because required reports are unavailable");
            return NotFound();
        }

        if (model == null) {
            _logger.LogWarning("Analysis rejected because selected injectors have different part numbers: {InjectorIds}", string.Join(", ", selectedIds));

            TempData["Error"] = _localizer["ErrorDiffirentInjectorPartNumber"].Value + _localizer["SymbolDot"];

            return RedirectToAction("Index", "Home");
        }

        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });

        if (stopwatch.ElapsedMilliseconds >= _loggingSettings.SlowOperationThresholds.AnalysisMs) {
            _logger.LogWarning("Analysis completed successfully for {Count} injectors and {TestCount} tests, but took longer than expected", model.Injectors.Count, model.AllTests.Count);
        }
        else {
            _logger.LogInformation("Analysis completed successfully for {Count} injectors and {TestCount} tests", model.Injectors.Count, model.AllTests.Count);
        }

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> GeneratePdf(List<string> selectedIds, List<string>? selectedTests, PdfLayoutModeEnum layoutMode = PdfLayoutModeEnum.Compact, [FromServices] IMemoryCache? memoryCache = null) {
        if (selectedIds == null || selectedIds.Count == 0) {
            _logger.LogWarning("PDF generation rejected because no injectors were selected");
            return RedirectToAction("Index", "Home");
        }

        if (selectedTests == null || selectedTests.Count == 0) {
            _logger.LogWarning("PDF generation rejected because no tests were selected");
            return BadRequest(_localizer["PDFSelectAtLeastOneTest"].Value + _localizer["SymbolDot"].Value);
        }

        var stopwatch = Stopwatch.StartNew();
        var (model, missingReports) = await BuildGeneratedModel(selectedIds, memoryCache);

        if (missingReports) {
            stopwatch.Stop();

            _logger.LogWarning("PDF generation rejected because required reports are unavailable");

            return NotFound();
        }

        if (model == null) {
            stopwatch.Stop();

            _logger.LogWarning("PDF generation rejected because selected injectors have different part numbers: {InjectorIds}", string.Join(", ", selectedIds));

            TempData["Error"] = _localizer["ErrorDiffirentInjectorPartNumber"].Value + _localizer["SymbolDot"];

            return RedirectToAction("Index", "Home");
        }

        var pdf = PDFService.Generate(model, layoutMode, selectedTests, _localizer, _timeZoneService);
        var fileName = $"Analyse-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf";

        stopwatch.Stop();

        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });

        if (stopwatch.ElapsedMilliseconds >= _loggingSettings.SlowOperationThresholds.PdfGenerationMs) {
            _logger.LogWarning(
                "PDF generated successfully for {InjectorCount} injectors and {TestCount} selected tests, but took longer than expected. File: {FileName}, size: {ByteCount} bytes",
                model.Injectors.Count, selectedTests.Count, fileName, pdf.Length);
        }
        else {
            _logger.LogInformation(
                "PDF generated successfully for {InjectorCount} injectors and {TestCount} selected tests. File: {FileName}, size: {ByteCount} bytes",
                model.Injectors.Count, selectedTests.Count, fileName, pdf.Length);
        }

        return File(pdf, "application/pdf", fileName);
    }

    private async Task<(GeneratedModel? Model, bool MissingReports)> BuildGeneratedModel(List<string> selectedIds, IMemoryCache? memoryCache) {
        var databaseIds = selectedIds.Where(id => !SimulatedReportService.IsFakeReportId(id)).Distinct().ToList();
        var fakeIds = selectedIds.Where(SimulatedReportService.IsFakeReportId).Distinct().ToList();

        var injectors = new List<TestResultViewModel>();
        var foundIds = new HashSet<string>();

        if (databaseIds.Count > 0) {
            var reports = await _db.TestReports
                .AsNoTracking()
                .Where(x => databaseIds.Contains(x.Id))
                .ToListAsync();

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
            if (memoryCache != null && memoryCache.TryGetValue<TestResultModel>(id, out var report) && report != null) {
                injectors.Add(new TestResultViewModel { Data = report });
                foundIds.Add(id);
            }
            else {
                _logger.LogWarning("Temporary fake test report {ReportId} was not found or has expired", id);
            }
        }

        var missingIds = selectedIds.Where(id => !foundIds.Contains(id)).Distinct().ToList();

        if (missingIds.Count > 0) {
            _logger.LogWarning("Only {FoundCount} of {RequestedCount} selected reports were found. Missing IDs: {MissingIds}", foundIds.Count, selectedIds.Distinct().Count(), string.Join(", ", missingIds));
        }

        if (injectors.Count == 0 || missingIds.Any(SimulatedReportService.IsFakeReportId)) {
            return (null, true);
        }

        if (!AnalysisService.HaveSamePartNumber(injectors)) { return (null, false); }

        var settings = await _settingsService.GetAsync();
        return (AnalysisService.BuildGeneratedModel(injectors, selectedIds, settings), false);
    }


}
