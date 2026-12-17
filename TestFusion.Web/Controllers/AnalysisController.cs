using TestFusion.Services.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using System.Diagnostics;
using TestFusion.Core;
using TestFusion.Core.Enums;
using TestFusion.Core.Interfaces;

namespace TestFusion.Web.Controllers;

public class AnalysisController : Controller {
    private readonly AnalysisWorkflowService _analysis;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ITimeZoneService _timeZoneService;
    private readonly ILogger<AnalysisController> _logger;
    private readonly IRuntimeSettingsReader _runtimeSettings;

    public AnalysisController(AnalysisWorkflowService analysis, IStringLocalizer<SharedResource> localizer, ITimeZoneService timeZoneService, ILogger<AnalysisController> logger, IRuntimeSettingsReader runtimeSettings) {
        _analysis = analysis;
        _localizer = localizer;
        _timeZoneService = timeZoneService;
        _logger = logger;
        _runtimeSettings = runtimeSettings;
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
    public async Task<IActionResult> Index(List<string> selectedIds) {
        if (selectedIds == null || selectedIds.Count == 0) {
            _logger.LogWarning("Analysis page requested without selected injectors");
            return RedirectToAction("Index", "Home");
        }

        var stopwatch = Stopwatch.StartNew();
        var (model, missingReports) = await _analysis.BuildGeneratedModelAsync(selectedIds);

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

        var diagnostics = await _runtimeSettings.GetDiagnosticsAsync();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });

        if (stopwatch.ElapsedMilliseconds >= diagnostics.AnalysisMs) {
            _logger.LogWarning("Analysis completed successfully for {Count} injectors and {TestCount} tests, but took longer than expected", model.Injectors.Count, model.AllTests.Count);
        }
        else {
            _logger.LogInformation("Analysis completed successfully for {Count} injectors and {TestCount} tests", model.Injectors.Count, model.AllTests.Count);
        }

        return View(model);
    }

    [HttpPost]
    public async Task<IActionResult> GeneratePdf(List<string> selectedIds, List<string>? selectedTests, PdfLayoutModeEnum layoutMode = PdfLayoutModeEnum.Compact) {
        if (selectedIds == null || selectedIds.Count == 0) {
            _logger.LogWarning("PDF generation rejected because no injectors were selected");
            return RedirectToAction("Index", "Home");
        }

        if (selectedTests == null || selectedTests.Count == 0) {
            _logger.LogWarning("PDF generation rejected because no tests were selected");
            return BadRequest(_localizer["PDFSelectAtLeastOneTest"].Value + _localizer["SymbolDot"].Value);
        }

        var stopwatch = Stopwatch.StartNew();
        var (model, missingReports) = await _analysis.BuildGeneratedModelAsync(selectedIds);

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

        var diagnostics = await _runtimeSettings.GetDiagnosticsAsync();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });

        if (stopwatch.ElapsedMilliseconds >= diagnostics.PdfGenerationMs) {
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

}
