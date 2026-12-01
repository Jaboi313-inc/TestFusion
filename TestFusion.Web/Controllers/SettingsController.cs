using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Models;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.WebModels;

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
        if (!TestSelectionWindow.IsValid(model.SamePartNumberGroupGapValue, model.SamePartNumberGroupGapUnit)) {
            const string errorKey = "SettingsSelectionWindowInvalid";
            ModelState.AddModelError(nameof(model.SamePartNumberGroupGapValue), _localizer?[errorKey].Value ?? errorKey);
        }

        var resultLimitError = ResultLimitSettings.GetValidationErrorKey(model.ResultLimitSettings);
        if (resultLimitError != null) {
            ModelState.AddModelError(nameof(model.ResultLimitSettings), _localizer?[resultLimitError].Value ?? resultLimitError);
        }

        if (!ModelState.IsValid) {
            var currentSettings = await _settingsService.GetForEditAsync();
            model.HasCarbonXPassword = currentSettings.HasCarbonXPassword;
            model.CurrentTestReportCount = currentSettings.CurrentTestReportCount;

            model.NavigationPages = model.NavigationPages
                .Where(page => !page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase))
                .ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase);

            return View(model);
        }

        await _settingsService.UpdateAsync(model);

        TempData["Success"] = "Instellingen zijn opgeslagen.";
        TempData["SuccessDuration"] = 4000;

        return RedirectToAction(nameof(Index), new {
            returnUrl = model.ReturnUrl
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetToDefaults(string? returnUrl) {
        await _settingsService.ResetToDefaultsAsync();

        TempData["Success"] = "De standaardinstellingen zijn hersteld.";
        TempData["SuccessDuration"] = 6000;

        return RedirectToAction(nameof(Index), new {
            returnUrl = string.IsNullOrWhiteSpace(returnUrl)
                ? null
                : Url.IsLocalUrl(returnUrl) ? returnUrl : null
        });
    }
}