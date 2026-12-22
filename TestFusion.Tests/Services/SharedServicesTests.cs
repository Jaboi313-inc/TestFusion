using System.Text.Json;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class SharedServicesTests {
    [Fact]
    public void BuildGeneratedModel_WhenGroupingDisabled_PreservesErrorSuffix() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        first.Tests[0].TestName = "Leak test";
        second.Tests[0].TestName = "Leak test : HP ERROR";
        var model = AnalysisService.BuildGeneratedModel([new() { Data = first }, new() { Data = second }], [first.Id, second.Id], new ApplicationSettings { GroupTestsByBaseName = false });
        Assert.NotNull(model);
        Assert.Equal(2, model.AllTests.Count);
        Assert.Contains(model.AllTests, test => test.TestName == "Leak test : HP ERROR");
    }

    [Fact]
    public void BuildGeneratedModel_NormalizesAndCombinesTests() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        first.Tests[0].TestName = "Leak test : SKIPPED";
        first.Tests[0].TestStatus = 1;
        second.Tests[0].TestName = "Leak test";
        var model = AnalysisService.BuildGeneratedModel([new() { Data = first }, new() { Data = second }], [first.Id, second.Id], new ApplicationSettings());

        Assert.NotNull(model);
        var test = Assert.Single(model.AllTests);
        Assert.Equal("Leak test", test.TestName);
        Assert.Equal(4, test.TestStatus);
        Assert.True(Assert.Single(model.Injectors[0].NormalizedTests).IsSkipped);
        Assert.False(Assert.Single(model.Injectors[1].NormalizedTests).IsSkipped);
    }

    [Fact]
    public void BuildGeneratedModel_DifferentPartNumbers_ReturnsNull() {
        var first = TestData.CreateResult("first", "PN-1");
        var second = TestData.CreateResult("second", "PN-2");
        Assert.Null(AnalysisService.BuildGeneratedModel([new() { Data = first }, new() { Data = second }], [first.Id, second.Id], new ApplicationSettings()));
    }

    [Fact]
    public void ValidateComparison_DetectsDifferentTestLimits() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        second.Tests[0].SubTests[0].Max += 1;
        var result = ComparisonValidationService.ValidateComparison([new() { Data = first }, new() { Data = second }], new TestStringLocalizer(), true);
        Assert.False(result.IsValid);
        Assert.Contains(result.Details, detail => detail.TargetId == ComparisonValidationService.GetValidationTargetId(second.Tests[0].TestId, new() { Data = second }));
    }

    [Fact]
    public void SimulatedReport_UsesUniqueObservedTestsAndConsistentMeasurements() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        second.Tests[0].TestName = "Leak test : HP ERROR";
        first.Tests.Add(new TestModel { TestName = "Warm Up : SKIPPED", TestStatus = 1, TestType = "" });
        var report = SimulatedReportService.CreateFakeTestReport([JsonSerializer.Serialize(first), JsonSerializer.Serialize(second)]);

        Assert.True(SimulatedReportService.IsFakeReportId(report.Id));
        Assert.Equal(2, report.Tests.Count);
        Assert.Equal(1, Assert.Single(report.Tests.Where(test => test.TestName == "Warm Up")).TestStatus);
        var sub = Assert.Single(Assert.Single(report.Tests.Where(test => test.TestName == "Leak test")).SubTests);
        Assert.All(sub.Results, value => Assert.Equal(Math.Round(value, 1), value));
        Assert.Equal(sub.Results.Any(value => value < sub.Min || value > sub.Max) ? 1 : 6, sub.ResultColor);
        Assert.EndsWith("%", sub.ResultAverage);
        Assert.Equal("first", first.Id);
        Assert.Equal("Leak test : HP ERROR", second.Tests[0].TestName);
    }

    [Fact]
    public void BuildUniqueTestOverview_IncludesKnownUnseenTestsAndObservedVariants() {
        var report = TestData.CreateResult("first");
        report.Tests[0].TestName = "Warm Up : HP ERROR";
        report.Tests.Add(new TestModel { TestName = "Warm Up : SKIPPED", TestStatus = 1, TestType = "" });
        var tests = TestOverviewService.BuildUniqueTestOverview([JsonSerializer.Serialize(report)], new TestStringLocalizer());
        var observed = Assert.Single(tests.Where(test => test.TestName == "Warm Up"));
        Assert.True(observed.ExistsInDatabase);
        Assert.False(observed.HasDescription);
        var known = Assert.Single(tests.Where(test => test.TestName == "CFL"));
        Assert.False(known.ExistsInDatabase);
        Assert.True(known.HasDescription);
    }

    [Fact]
    public void ParseLogLine_ParsesTemplateAndDuration() {
        var entry = DebugLogService.ParseLogLine("""{"@t":"2026-10-18T12:00:00Z","@mt":"Processed {ReportId}","ReportId":"123","DurationMs":12,"SourceContext":"TestFusion.Services.SyncService"}""", "worker-test.jsonl");
        Assert.NotNull(entry);
        Assert.Equal("Processed 123", entry.Message);
        Assert.Equal("Synchronization", entry.Category);
        Assert.Equal(12L, entry.DurationMs.GetValueOrDefault());
        Assert.Single(DebugLogService.FilterLogs([entry], "worker", "Synchronization", "Information", "123"));
    }

    [Fact]
    public void ParseLogLine_RecognizesMauiDebugLogs() {
        var entry = DebugLogService.ParseLogLine("""{"@t":"2026-10-18T12:00:00Z","@mt":"Debug opened","SourceContext":"TestFusion.Maui.Views.DebugPage"}""", "maui-test.jsonl");
        Assert.NotNull(entry);
        Assert.Equal("MAUI", entry.Application);
        Assert.Equal("Debug", entry.Category);
        Assert.Single(DebugLogService.FilterLogs([entry], "MAUI", null, null, null));
    }

    [Fact]
    public void BuildTimeGroups_SplitsOnlyWhenGapExceedsLimit() {
        var start = DateTimeOffset.UtcNow;
        var reports = new[] { TestData.CreateReport("a", "PN-1", start), TestData.CreateReport("b", "PN-1", start.AddMinutes(60)), TestData.CreateReport("c", "PN-1", start.AddMinutes(121)), TestData.CreateReport("d", "PN-2", start.AddMinutes(200)) };
        var groups = TestSelectionWindow.BuildTimeGroups(reports, 60);
        Assert.Equal(0, groups["a"]);
        Assert.Equal(0, groups["b"]);
        Assert.Equal(1, groups["c"]);
        Assert.Equal(0, groups["d"]);
    }

    [Fact]
    public void SettingsMapper_MapsGeneralSettingsAndNavigation() {
        var settings = new ApplicationSettings();
        var model = SettingsMapper.ToEditModel(settings, 8, null);
        Assert.Equal(8, model.CurrentTestReportCount);
        Assert.Contains("Home/Index", model.NavigationPages.Keys);
        model.GroupTestsByBaseName = !settings.GroupTestsByBaseName;
        SettingsMapper.ApplyGeneralSettings(settings, model, 120);
        Assert.Equal(model.GroupTestsByBaseName, settings.GroupTestsByBaseName);
        Assert.Equal(120, settings.SamePartNumberGroupGapMinutes);
    }

    [Fact]
    public void JsonHelper_RecognizesEquivalentObjects() {
        Assert.True(JsonHelper.JsonEquals("{\"a\":1,\"b\":2}", "{\"b\":2,\"a\":1}"));
        Assert.False(JsonHelper.JsonEquals("{\"a\":1}", "{\"a\":2}"));
    }
}
