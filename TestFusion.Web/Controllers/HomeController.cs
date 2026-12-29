using TestFusion.Services.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Web.Controllers;

public class HomeController : Controller {
    private readonly TestReportService _reports;
    private readonly ISyncService _sync;

    public HomeController(TestReportService reports, ISyncService sync) {
        _reports = reports;
        _sync = sync;
    }

    public async Task<IActionResult> Index(
        int? resultLimit = null,
        string? partNumber = null,
        string? brand = null,
        string? type = null,
        string? customerName = null,
        string? customerPhone = null,
        string? customerMail = null,
        string? customerNotes = null,
        string? testNotes = null,
        string? injectorSerialNumber = null,
        DateTime? dateFrom = null,
        DateTime? dateTo = null) {
        const string cookieName = "TestFusion.ResultLimit";

        var filter = new TestReportFilter {
            PartNumber = partNumber,
            Brand = brand,
            Type = type,
            CustomerName = customerName,
            CustomerPhone = customerPhone,
            CustomerMail = customerMail,
            CustomerNotes = customerNotes,
            TestNotes = testNotes,
            InjectorSerialNumber = injectorSerialNumber,
            DateFrom = dateFrom,
            DateTo = dateTo,
        };
        int? savedLimit = Request.Cookies.TryGetValue(cookieName, out var savedValue) && int.TryParse(savedValue, out var saved) ? saved : null;
        var result = await _reports.GetReportListAsync(filter, resultLimit, savedLimit);

        if (result.RequestedLimitAccepted) {
            Response.Cookies.Append(cookieName, result.SelectedLimit.ToString(), new CookieOptions {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Path = "/"
            });
        }

        ViewBag.ResultLimit = result.SelectedLimit;
        ViewBag.ResultLimitOptions = result.AllowedLimits;
        ViewBag.TotalCount = result.TotalCount;
        ViewBag.HasActiveFilters = result.HasActiveFilters;
        ViewBag.SamePartNumberGroupGapMinutes = result.SamePartNumberGroupGapMinutes;
        ViewBag.InjectorOverview = result.InjectorOverview;
        return View(result.Reports);
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> SynchronizationStatus([FromServices] ISynchronizationStatusService statusService, [FromServices] IStringLocalizer<SharedResource> localizer, [FromServices] ITimeZoneService timeZoneService, CancellationToken cancellationToken) {
        var status = await statusService.GetAsync(cancellationToken);
        return Json(new { text = SynchronizationStatusDisplay.Format(status, localizer, timeZoneService), databaseUnavailable = status.DatabaseUnavailable, hasCarbonXCredentials = status.HasCarbonXCredentials });
    }

    [HttpPost]
    public async Task<IActionResult> Refresh() {
        try { await _sync.RunSync(); }
        catch (MissingCarbonXCredentialsException) { TempData["CarbonXCredentialsMissing"] = true; }
        return RedirectToAction(nameof(Index));
    }
}
