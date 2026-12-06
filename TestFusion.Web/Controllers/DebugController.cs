using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.TestResult;
using TestFusion.Data;
using TestFusion.Services.Services;
using TestFusion.Web.Models;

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
        return Json(tests.Select(x => x.TestName).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> DownloadUniqueTests() {
        var tests = await GetUniqueTestOverviewAsync();
        return DownloadTestsJson(tests.Select(x => x.TestName).ToList(), "unique-tests.json");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadTestDescriptions() {
        var tests = await GetUniqueTestOverviewAsync();
        return DownloadTestsJson(tests.Select(x => new { testName = x.TestName, description = x.Description }).ToList(), "test-descriptions.json");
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
        var data = new {
            summary = new {
                total = resources.Count,
                unlinked = resources.Count(x => !x.IsLinked),
                missingDutch = resources.Count(x => !x.HasDutchDescription),
                missingEnglish = resources.Count(x => !x.HasEnglishDescription)
            },
            resources = resources.Select(x => new {
                resourceKey = x.ResourceKey,
                testNames = x.TestNames,
                dutchDescription = x.DutchDescription,
                englishDescription = x.EnglishDescription,
                isLinked = x.IsLinked,
                hasDutchDescription = x.HasDutchDescription,
                hasEnglishDescription = x.HasEnglishDescription,
                hasIssue = x.HasIssue
            }).ToList()
        };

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
        var json = JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions { WriteIndented = true });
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
        var observedTests = reports
            .Select(x => JsonSerializer.Deserialize<TestResultModel>(x))
            .OfType<TestResultModel>()
            .SelectMany(report => report.Tests.Select(test => new {
                TestName = NormalizeTestName(test.TestName),
                PartBrand = report.PartBrand?.Trim() ?? string.Empty,
                ExistsInDatabase = true
            }))
            .Where(x => !string.IsNullOrWhiteSpace(x.TestName));

        var knownTests = TestDescriptionResolver.GetKnownTests().Select(test => new {
            TestName = test.TestName,
            PartBrand = test.PartBrand ?? string.Empty,
            ExistsInDatabase = false
        });

        return observedTests.Concat(knownTests)
            .GroupBy(x => x.TestName, StringComparer.OrdinalIgnoreCase)
            .Select(group => {
                var descriptions = group
                    .Select(x => x.PartBrand)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(brand => TestDescriptionResolver.GetDescriptionKey(group.Key, brand))
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Select(key => _localizer[key])
                    .Where(resource => !resource.ResourceNotFound && !string.IsNullOrWhiteSpace(resource.Value))
                    .Select(resource => resource.Value.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(description => description, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return new DebugUniqueTestRow(group.Key, descriptions.Count == 0 ? null : string.Join(" | ", descriptions), group.Any(x => x.ExistsInDatabase));
            })
            .OrderBy(x => x.TestName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private List<DebugDescriptionResourceRow> BuildDescriptionResourceOverview() {
        var dutch = GetDescriptionResources("nl-NL");
        var english = GetDescriptionResources("en-US");
        var mappings = TestDescriptionResolver.GetKnownDescriptionMappings()
            .GroupBy(x => x.ResourceKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(x => x.TestName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.Ordinal);

        return mappings.Keys.Concat(dutch.Keys).Concat(english.Keys)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .Select(key => new DebugDescriptionResourceRow(
                key,
                mappings.TryGetValue(key, out var tests) ? tests : new List<string>(),
                dutch.GetValueOrDefault(key),
                english.GetValueOrDefault(key)))
            .ToList();
    }

    private Dictionary<string, string> GetDescriptionResources(string cultureName) {
        var previousCulture = CultureInfo.CurrentUICulture;

        try {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);

            return _localizer.GetAllStrings(includeParentCultures: false)
                .Where(x => x.Name.StartsWith("TestDescription", StringComparison.Ordinal) && !x.ResourceNotFound)
                .GroupBy(x => x.Name, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.First().Value.Trim(), StringComparer.Ordinal);
        }
        catch (System.Resources.MissingManifestResourceException) {
            _logger.LogWarning("No description resources found for culture {Culture}", cultureName);
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
        finally {
            CultureInfo.CurrentUICulture = previousCulture;
        }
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

    private async Task<List<TestModel>> GetAllUniqueTestsAsync() {
        var reports = await _db.TestReports
            .AsNoTracking()
            .Where(x => !x.Id.StartsWith("FAKE-"))
            .Select(x => x.Json)
            .ToListAsync();

        var tests = reports
            .Select(x => JsonSerializer.Deserialize<TestResultModel>(x))
            .OfType<TestResultModel>()
            .SelectMany(x => x.Tests)
            .GroupBy(x => NormalizeTestName(x.TestName), StringComparer.OrdinalIgnoreCase)
            .Select(x => x
                .OrderBy(t => t.TestStatus == 1)
                .ThenByDescending(t => t.SubTests?.Count ?? 0)
                .First())
            .ToList();

        foreach (var test in tests) {
            test.TestName = NormalizeTestName(test.TestName);
        }

        _logger.LogInformation("Found {TestCount} unique tests across {ReportCount} stored reports", tests.Count, reports.Count);

        return tests.OrderBy(x => x.TestName).ToList();
    }

    private static string NormalizeTestName(string name) {
        return name.Split(" : ", 2, StringSplitOptions.None)[0].Trim();
    }

    private async Task<TestResultModel> CreateFakeTestReportAsync() {
        var tests = await GetAllUniqueTestsAsync();
        var id = $"FAKE-{Guid.NewGuid():N}";

        for (var i = 0; i < tests.Count; i++) {
            var test = tests[i];

            test.TestId = i + 1;
            test.TestOrder = i + 1;

            GenerateFakeTestResults(test);
        }

        return new TestResultModel {
            Id = id,
            TimeOffTesting = DateTimeOffset.UtcNow,

            PartNumber = "FAKE-0001",
            PartBrand = "Test Brand",
            PartType = "Test Injector",

            CustomerName = "Test Customer",
            CustomerPhone = "0000000000",
            CustomerMail = "test@example.com",
            CustomerNotes = "Automatically generated test customer",

            TestNotes = "SIMULATED REPORT - Not actual measurements",
            InjectorSerialNumber = id,

            Tests = tests
        };
    }

    private static void GenerateFakeTestResults(TestModel test) {
        if (test.TestStatus == 1 || test.SubTests == null || test.SubTests.Count == 0 || test.SubTests.Any(x => x.Min > x.Max)) {
            test.TestStatus = 1;
            test.TestTime = 0;
            test.TestResponseTime = 0;
            test.TestType = string.Empty;
            test.SubTests = new List<SubTestModel>();
            return;
        }

        test.TestStatus = 4;
        test.TestTime = Random.Shared.Next(10, 61);
        test.TestResponseTime = test.TestResponseTime > 0 ? Random.Shared.Next(10, 101) : 0;

        foreach (var subTest in test.SubTests) {
            GenerateFakeSubTestResults(subTest);
        }
    }

    private static void GenerateFakeSubTestResults(SubTestModel subTest) {
        var resultCount = subTest.Results?.Count > 0 ? subTest.Results.Count : 4;
        var hasBlueRange = subTest.BlueMin >= subTest.Min && subTest.BlueMax <= subTest.Max && subTest.BlueMin <= subTest.BlueMax;

        var greenRanges = new List<(decimal Min, decimal Max)>();

        if (hasBlueRange) {
            if (subTest.Min < subTest.BlueMin) {
                greenRanges.Add((subTest.Min, (subTest.Min + subTest.BlueMin) / 2));
            }

            if (subTest.Max > subTest.BlueMax) {
                greenRanges.Add(((subTest.BlueMax + subTest.Max) / 2, subTest.Max));
            }
        }
        else {
            greenRanges.Add((subTest.Min, subTest.Max));
        }

        var chance = Random.Shared.Next(100);
        decimal min;
        decimal max;

        if (chance >= 80) {
            var deviation = Math.Max((subTest.Max - subTest.Min) * 0.1m, 0.000001m);

            if (subTest.Min >= deviation * 3 && Random.Shared.Next(2) == 0) {
                min = subTest.Min - deviation * 3;
                max = subTest.Min - deviation;
            }
            else {
                min = subTest.Max + deviation;
                max = subTest.Max + deviation * 3;
            }
        }
        else if (hasBlueRange && (chance < 40 || greenRanges.Count == 0)) {
            min = subTest.BlueMin;
            max = subTest.BlueMax;
        }
        else {
            var range = greenRanges[Random.Shared.Next(greenRanges.Count)];
            min = range.Min;
            max = range.Max;
        }

        subTest.Results = Enumerable.Range(0, resultCount)
            .Select(_ => GenerateRandomValue(min, max))
            .ToList();

        var resultMin = subTest.Results.Min();
        var resultAverage = subTest.Results.Average();
        var resultMax = subTest.Results.Max();

        subTest.ResultMin = CalculateDeviationPercentage(resultMin, subTest.Min, subTest.Max);
        subTest.ResultAverage = CalculateDeviationPercentage(resultAverage, subTest.Min, subTest.Max);
        subTest.ResultMax = CalculateDeviationPercentage(resultMax, subTest.Min, subTest.Max);

        if (resultMin < subTest.Min || resultMax > subTest.Max) {
            subTest.ResultColor = 1;
        }
        else if (hasBlueRange && resultMin >= subTest.BlueMin && resultMax <= subTest.BlueMax) {
            subTest.ResultColor = 5;
        }
        else {
            subTest.ResultColor = 6;
        }
    }

    private static decimal GenerateRandomValue(decimal min, decimal max) {
        var roundedMin = Math.Ceiling(min * 10) / 10;
        var roundedMax = Math.Floor(max * 10) / 10;

        var value = min + (decimal)Random.Shared.NextDouble() * (max - min);
        value = Math.Round(value, 1, MidpointRounding.AwayFromZero);

        if (roundedMin > roundedMax) {
            return value;
        }

        return Math.Clamp(value, roundedMin, roundedMax);
    }

    private static string CalculateDeviationPercentage(decimal value, decimal min, decimal max) {
        var target = (min + max) / 2;
        var tolerance = (max - min) / 2;

        if (tolerance == 0) {
            return value == target ? "0%" : string.Empty;
        }

        var percentage = Math.Round((value - target) / tolerance * 100, 0, MidpointRounding.AwayFromZero);
        return percentage.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%";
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
        var logs = FilterLogs(LoadLogs(5000), application, category, level, search);
        var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");

        if (format.Equals("json", StringComparison.OrdinalIgnoreCase)) {
            var json = JsonSerializer.Serialize(logs.Select(log => new {
                timestamp = log.Timestamp.ToLocalTime(),
                application = log.Application,
                category = log.Category,
                level = log.Level,
                message = log.Message,
                durationMs = log.DurationMs,
                source = log.SourceContext,
                exception = log.Exception,
                properties = log.Properties
            }), new JsonSerializerOptions { WriteIndented = true });

            return File(Encoding.UTF8.GetBytes(json), "application/json", $"testfusion-logs-{timestamp}.json");
        }

        var text = new StringBuilder();

        foreach (var log in logs) {
            text.Append(log.Timestamp.ToLocalTime().ToString("dd-MM-yyyy HH:mm:ss"));
            text.Append(" | ").Append(log.Application);
            text.Append(" | ").Append(log.Category);
            text.Append(" | ").Append(log.Level);
            text.Append(" | ").AppendLine(log.Message);

            if (log.DurationMs.HasValue) {
                text.AppendLine($"  Duration: {log.DurationMs.Value} ms");
            }

            text.AppendLine($"  Source: {log.SourceContext}");

            foreach (var property in log.Properties) {
                text.AppendLine($"  {property.Key}: {property.Value}");
            }

            if (!string.IsNullOrWhiteSpace(log.Exception)) {
                text.AppendLine($"  Exception: {log.Exception}");
            }

            text.AppendLine();
        }

        return File(Encoding.UTF8.GetBytes(text.ToString()), "text/plain", $"testfusion-logs-{timestamp}.txt");
    }

    private static List<DebugLogEntry> FilterLogs(IEnumerable<DebugLogEntry> logs, string? application, string? category, string? level, string? search) {
        var filtered = logs;

        if (!string.IsNullOrWhiteSpace(application)) filtered = filtered.Where(log => log.Application.Equals(application, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(category)) filtered = filtered.Where(log => log.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(level)) filtered = filtered.Where(log => log.Level.Equals(level, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(search)) {
            filtered = filtered.Where(log => {
                var searchable = string.Join(" ", new[] { log.Message, log.SourceContext, log.Application, log.Category, log.Level, log.Exception ?? string.Empty, log.DurationMs?.ToString() ?? string.Empty }.Concat(log.Properties.Select(property => $"{property.Key} {property.Value}")));
                return searchable.Contains(search, StringComparison.OrdinalIgnoreCase);
            });
        }

        return filtered.OrderByDescending(log => log.Timestamp).ToList();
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

    private List<DebugLogEntry> LoadLogs(int maxEntries) {
        var logDirectory = GetLogDirectory();

        if (!Directory.Exists(logDirectory)) {
            return [];
        }

        var files = Directory
            .EnumerateFiles(logDirectory, "*.jsonl")
            .Where(path => {
                var name = Path.GetFileName(path);
                return name.StartsWith("web-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("worker-", StringComparison.OrdinalIgnoreCase);
            })
            .OrderByDescending(System.IO.File.GetLastWriteTimeUtc)
            .ToList();

        var entries = new List<DebugLogEntry>();

        foreach (var file in files) {
            entries.AddRange(ReadLogFile(file, maxEntries));
        }

        return entries
            .OrderByDescending(x => x.Timestamp)
            .Take(maxEntries)
            .ToList();
    }

    private IEnumerable<DebugLogEntry> ReadLogFile(string filePath, int maxEntries) {
        var lines = new Queue<string>();

        try {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);

            while (reader.ReadLine() is { } line) {
                lines.Enqueue(line);

                if (lines.Count > maxEntries) {
                    lines.Dequeue();
                }
            }
        }
        catch (Exception ex) {
            _logger.LogWarning(ex, "Failed to read log file {LogFile}", filePath);
            yield break;
        }

        foreach (var line in lines) {
            var entry = ParseLogLine(line, filePath);

            if (entry != null) {
                yield return entry;
            }
        }
    }

    private static DebugLogEntry? ParseLogLine(string line, string filePath) {
        try {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;

            if (!root.TryGetProperty("@t", out var timestampElement) ||
                !DateTimeOffset.TryParse(timestampElement.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp)) {
                return null;
            }

            var level = root.TryGetProperty("@l", out var levelElement)
                ? levelElement.GetString() ?? "Information"
                : "Information";

            var fullSourceContext = root.TryGetProperty("SourceContext", out var sourceElement)
                ? GetJsonValue(sourceElement)
                : string.Empty;

            var sourceContext = fullSourceContext;

            if (sourceContext.Contains('.')) {
                sourceContext = sourceContext[(sourceContext.LastIndexOf('.') + 1)..];
            }

            var properties = new Dictionary<string, string>();

            foreach (var property in root.EnumerateObject()) {
                if (property.Name.StartsWith('@') || property.Name == "SourceContext") {
                    continue;
                }

                properties[property.Name] = GetJsonValue(property.Value);
            }

            var message = root.TryGetProperty("@m", out var renderedMessageElement)
                ? renderedMessageElement.GetString() ?? string.Empty
                : root.TryGetProperty("@mt", out var templateElement)
                    ? RenderMessage(templateElement.GetString() ?? string.Empty, properties)
                    : string.Empty;

            long? durationMs = null;

            if (properties.TryGetValue("DurationMs", out var durationValue) && long.TryParse(durationValue, out var parsedDuration)) {
                durationMs = parsedDuration;
            }
            else if (properties.TryGetValue("ElapsedMilliseconds", out var elapsedValue) && long.TryParse(elapsedValue, out var parsedElapsed)) {
                durationMs = parsedElapsed;
            }

            properties.Remove("DurationMs");
            properties.Remove("ElapsedMilliseconds");

            var exception = root.TryGetProperty("@x", out var exceptionElement)
                ? exceptionElement.GetString()
                : null;

            var fileName = Path.GetFileName(filePath);
            var application = fileName.StartsWith("worker-", StringComparison.OrdinalIgnoreCase) ? "Worker" : "Web";

            return new DebugLogEntry {
                Timestamp = timestamp,
                Application = application,
                Category = GetLogCategory(fullSourceContext),
                Level = level,
                SourceContext = sourceContext,
                Message = message,
                DurationMs = durationMs,
                Exception = exception,
                Properties = properties
            };
        }
        catch (JsonException) {
            return null;
        }
    }

    private static string GetLogCategory(string sourceContext) {
        if (sourceContext.Contains("AnalysisController", StringComparison.OrdinalIgnoreCase)) return "Analysis";
        if (sourceContext.Contains("Settings", StringComparison.OrdinalIgnoreCase)) return "Settings";
        if (sourceContext.Contains("SyncService", StringComparison.OrdinalIgnoreCase) || sourceContext.Equals("Worker", StringComparison.OrdinalIgnoreCase)) return "Synchronization";
        if (sourceContext.Contains("PlaywrightService", StringComparison.OrdinalIgnoreCase)) return "CarbonX";
        if (sourceContext.Contains("RequestLoggingMiddleware", StringComparison.OrdinalIgnoreCase)) return "Navigation";
        if (sourceContext.Contains("DebugController", StringComparison.OrdinalIgnoreCase)) return "Debug";
        if (sourceContext.Contains("LogRetention", StringComparison.OrdinalIgnoreCase)) return "Maintenance";
        if (sourceContext.Contains("EntityFramework", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("DbContext", StringComparison.OrdinalIgnoreCase)) return "Database";
        if (sourceContext.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) || sourceContext.StartsWith("System", StringComparison.OrdinalIgnoreCase)) return "System";

        return "Application";
    }

    private static string RenderMessage(string template, IReadOnlyDictionary<string, string> properties) {
        return Regex.Replace(template, @"\{[@$]?([A-Za-z0-9_]+)(?:[^}]*)\}", match => {
            var key = match.Groups[1].Value;
            return properties.TryGetValue(key, out var value) ? value : match.Value;
        });
    }

    private static string GetJsonValue(JsonElement element) {
        return element.ValueKind switch {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Null => string.Empty,
            _ => element.GetRawText()
        };
    }

    private string GetLogDirectory() {
        var parentDirectory = Directory.GetParent(_environment.ContentRootPath)?.FullName ?? _environment.ContentRootPath;
        return Path.Combine(parentDirectory, "logs");
    }

    private static string FormatJson(string json) {
        if (string.IsNullOrWhiteSpace(json)) {
            return string.Empty;
        }

        try {
            using var document = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException) {
            return json;
        }
    }

    private static bool JsonEquals(string firstJson, string secondJson) {
        try {
            var first = JsonNode.Parse(firstJson);
            var second = JsonNode.Parse(secondJson);

            return JsonNode.DeepEquals(first, second);
        }
        catch (JsonException) {
            return string.Equals(firstJson.Trim(), secondJson.Trim(), StringComparison.Ordinal);
        }
    }
}