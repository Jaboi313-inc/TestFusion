using TestFusion.Core.Helpers;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Web.Controllers;

public class SettingsController : Controller {
    private readonly ISettingsService _settingsService;
    private readonly IStringLocalizer<SharedResource>? _localizer;

    public SettingsController(ISettingsService settingsService, IStringLocalizer<SharedResource>? localizer = null) {
        _settingsService = settingsService;
        _localizer = localizer;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? returnUrl) {
        var model = await _settingsService.GetForEditAsync();

        model.NavigationPages = model.NavigationPages
            .Where(page => !page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase);

        model.ReturnUrl = string.IsNullOrWhiteSpace(returnUrl)
            ? null
            : Url.IsLocalUrl(returnUrl) ? returnUrl : null;

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(SettingsViewModel model) {
        if (model.Worker is { Enabled: false }) {
            ModelState.Remove("Worker.IntervalMinutes");
            ModelState.Remove("Worker.AutomaticMaxReportsPerSync");
        }

        foreach (var error in SettingsValidationHelper.Validate(model)) {
            if (ModelState.GetFieldValidationState(error.Key) != Microsoft.AspNetCore.Mvc.ModelBinding.ModelValidationState.Invalid) {
                ModelState.AddModelError(error.Key, _localizer?[error.Value].Value ?? error.Value);
            }
        }

        if (!ModelState.IsValid) {
            var currentSettings = await _settingsService.GetForEditAsync();
            model.HasCarbonXPassword = currentSettings.HasCarbonXPassword;
            model.CurrentTestReportCount = currentSettings.CurrentTestReportCount;
            if (model.Worker is { Enabled: false }) {
                model.Worker.IntervalMinutes = currentSettings.Worker.IntervalMinutes;
                model.Worker.AutomaticMaxReportsPerSync = currentSettings.Worker.AutomaticMaxReportsPerSync;
            }

            model.NavigationPages = model.NavigationPages
                .Where(page => !page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase);

            return View(model);
        }

        await _settingsService.UpdateAsync(model);

        TempData["Success"] = _localizer == null ? "SettingsSaved" : _localizer["SettingsSaved"].Value + _localizer["SymbolDot"].Value;
        TempData["SuccessDuration"] = 4000;

        return RedirectToAction(nameof(Index), new {
            returnUrl = model.ReturnUrl
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult PreviewResultLimits([FromBody] ResultLimitSettings? settings, int currentTotal = 0) {
        if (!ModelState.IsValid || ResultLimitSettings.GetValidationErrorKey(settings) != null) { return BadRequest(); }
        return Json(SettingsValidationHelper.GetResultLimitPreview(currentTotal, settings!));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetToDefaults(string? returnUrl) {
        await _settingsService.ResetToDefaultsAsync();

        TempData["Success"] = _localizer == null ? "SettingsDefaultsRestored" : _localizer["SettingsDefaultsRestored"].Value + _localizer["SymbolDot"].Value;
        TempData["SuccessDuration"] = 6000;

        return RedirectToAction(nameof(Index), new {
            returnUrl = string.IsNullOrWhiteSpace(returnUrl)
                ? null
                : Url.IsLocalUrl(returnUrl) ? returnUrl : null
        });
    }
}
