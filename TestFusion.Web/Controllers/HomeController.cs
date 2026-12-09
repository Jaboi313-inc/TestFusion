using TestFusion.Data.Queries;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;

namespace TestFusion.Web.Controllers;

public class HomeController : Controller {
    private readonly AppDbContext _db;
    private readonly ISyncService _sync;
    private readonly ITimeZoneService _timeZoneService;

    public HomeController(AppDbContext db, ISyncService sync, ITimeZoneService timeZoneService) {
        _db = db;
        _sync = sync;
        _timeZoneService = timeZoneService;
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

        var totalCount = await _db.TestReports.CountAsync();
        var applicationSettings = await _db.ApplicationSettings
            .AsNoTracking()
            .Where(x => x.Id == 1)
            .Select(x => new { x.ResultLimitSettingsJson, x.SamePartNumberGroupGapMinutes })
            .FirstOrDefaultAsync();
        var resultLimitSettings = ResultLimitSettings.FromJson(applicationSettings?.ResultLimitSettingsJson);
        var allowedLimits = ResultLimitOptionBuilder.Create(totalCount, resultLimitSettings);

        int selectedLimit;

        if (resultLimit.HasValue && (resultLimit.Value == 0 || allowedLimits.Contains(resultLimit.Value))) {
            selectedLimit = resultLimit.Value;
            Response.Cookies.Append(cookieName, selectedLimit.ToString(), new CookieOptions {
                Expires = DateTimeOffset.UtcNow.AddYears(1),
                IsEssential = true,
                HttpOnly = true,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps,
                Path = "/"
            });
        }
        else if (Request.Cookies.TryGetValue(cookieName, out var savedValue) &&
                 int.TryParse(savedValue, out var savedLimit) &&
                 (savedLimit == 0 || allowedLimits.Contains(savedLimit))) {
            selectedLimit = savedLimit;
        }
        else {
            selectedLimit = allowedLimits.Contains(50) ? 50 : allowedLimits.FirstOrDefault();
        }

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
        var hasActiveFilters = filter.HasActiveFilters;
        var query = _db.TestReports.AsNoTracking().ApplyFilters(filter, _timeZoneService);

        var orderedQuery = query.OrderByDescending(x => x.TimeOffTesting);
        List<TestReportModel> items;

        if (hasActiveFilters || selectedLimit == 0) {
            items = await orderedQuery.ToListAsync();
        }
        else {
            items = await orderedQuery.Take(selectedLimit).ToListAsync();
        }

        ViewBag.ResultLimit = selectedLimit;
        ViewBag.ResultLimitOptions = allowedLimits;
        ViewBag.TotalCount = totalCount;
        ViewBag.HasActiveFilters = hasActiveFilters;
        ViewBag.SamePartNumberGroupGapMinutes = TestSelectionWindow.Normalize(
            applicationSettings?.SamePartNumberGroupGapMinutes ?? TestSelectionWindow.DefaultMinutes);

        return View(items);
    }

    [HttpPost]
    public async Task<IActionResult> Refresh() {
        await _sync.RunSync();
        return RedirectToAction(nameof(Index));
    }
}
