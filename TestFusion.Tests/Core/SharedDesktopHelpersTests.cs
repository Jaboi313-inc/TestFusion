using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;

namespace TestFusion.Tests.Core;

public class SharedDesktopHelpersTests {
    [Theory]
    [InlineData("Leak test : skipped", "Leak test")]
    [InlineData("iVM.04:HP ERROR", "iVM.04")]
    [InlineData("   ", "")]
    public void NormalizeTestName_DefaultGrouping_ReturnsBaseName(string name, string expected) {
        Assert.Equal(expected, AnalysisHelper.NormalizeTestName(name));
    }

    [Fact]
    public void GetStatistics_ReturnsActualMeasurements() {
        Assert.Equal((1m, 2m, 3m), TestResultHelper.GetStatistics([1m, 2m, 3m]));
        Assert.Equal((20m, 10m), TestResultHelper.GetLimit(10m, 30m));
        Assert.Equal("+50%", TestResultHelper.CalculateDeviationPercentage(25m, 10m, 30m));
    }

    [Theory]
    [InlineData(9, 15, 1)]
    [InlineData(14, 16, 5)]
    [InlineData(11, 16, 6)]
    public void ClassifySimulatedResult_UsesLimits(int min, int max, int expected) {
        var tank = new SubTestModel { Min = 10, Max = 20, BlueMin = 14, BlueMax = 16 };
        Assert.Equal(expected, TestResultHelper.ClassifySimulatedResult(tank, min, max, true));
    }

    [Fact]
    public void PartNumberComparer_OrdersDigitsLettersThenOtherCharacters() {
        string[] input = ["#2", "B", "A", "9", "2", "a"];
        Assert.Equal(new[] { "2", "9", "A", "a", "B", "#2" }, input.OrderBy(x => x, PartNumberComparer.Instance));
    }

    [Fact]
    public void SelectionHelper_UsesPartNumberAndTimeGroup() {
        var start = DateTimeOffset.UtcNow;
        var first = new TestReportModel { Id = "1", PartNumber = "A", TimeOffTesting = start };
        var second = new TestReportModel { Id = "2", PartNumber = "A", TimeOffTesting = start.AddMinutes(10) };
        var third = new TestReportModel { Id = "3", PartNumber = "A", TimeOffTesting = start.AddHours(2) };
        var other = new TestReportModel { Id = "4", PartNumber = "B", TimeOffTesting = start };
        Assert.True(InjectorSelectionHelper.CanCompare([first, second]));
        Assert.False(InjectorSelectionHelper.CanCompare([first, other]));
        Assert.Equal(new[] { "1", "2" }, InjectorSelectionHelper.GetSameTimeGroupReports([first, second, third, other], first, 30).Select(x => x.Id));
    }

    [Fact]
    public void ResultLimitPreview_UsesSameBuilderAsReportList() {
        var settings = ResultLimitSettings.CreateDefault();
        var rows = SettingsValidationHelper.GetResultLimitPreview(90, settings);
        Assert.Equal(90, rows[0].Total);
        Assert.Single(rows.Where(row => row.Total == 90));
        foreach (var row in rows) { Assert.Equal(ResultLimitOptionBuilder.Create(row.Total, settings), row.Options); }
    }

    [Fact]
    public void ResultCodeSeven_PreservesExistingSelectionAndPdfColors() {
        Assert.True(TestResultStatusHelper.IsRedSelection(7));
        Assert.False(TestResultStatusHelper.UsesRedBackground(7));
        Assert.Equal("#FFFFFF", AnalysisHelper.GetResultBackgroundColor(7));
    }
}
