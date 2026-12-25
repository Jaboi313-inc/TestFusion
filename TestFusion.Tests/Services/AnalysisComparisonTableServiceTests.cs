using TestFusion.Core.Enums;
using TestFusion.Core.Models;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class AnalysisComparisonTableServiceTests {
    [Fact]
    public void Create_UsesCustomerGroupsAndActualResults() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        var third = TestData.CreateResult("third");
        second.Tests[0].SubTests[0].ResultColor = 5;
        third.Tests[0].SubTests[0].ResultColor = 1;
        third.CustomerName = "Other customer";

        var model = AnalysisService.BuildGeneratedModel([new() { Data = first }, new() { Data = second }, new() { Data = third }],
            [first.Id, second.Id, third.Id], new ApplicationSettings())!;
        var table = CreateTable(model);

        Assert.Equal(3, table.InjectorCount);
        Assert.Equal(new[] { 1, 2, 1 }, table.Rows[0].Cells.Select(cell => cell.ColumnSpan));
        Assert.All(table.Rows, row => Assert.Equal(4, row.Cells.Sum(cell => cell.ColumnSpan)));

        var resultRow = Assert.Single(table.Rows.Where(row => row.Cells.Any(cell => cell.ResultColor.HasValue)));
        Assert.Equal(new int?[] { null, 6, 5, 1 }, resultRow.Cells.Select(cell => cell.ResultColor));
        Assert.Contains($"TestAvg: {3m:0.0} OK", resultRow.Cells[1].Text);
        Assert.Contains($"{2m:0.0} | {3m:0.0} | {4m:0.0}", resultRow.Cells[1].Text);
    }

    [Fact]
    public void Create_ProvidesContiguousHeaderRowsAndSingleTestInformationColumn() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        second.CustomerName = "Other customer";
        var model = AnalysisService.BuildGeneratedModel([new() { Data = first }, new() { Data = second }],
            [first.Id, second.Id], new ApplicationSettings())!;
        var table = CreateTable(model);

        Assert.Equal(3, table.Rows.TakeWhile(row => row.Cells.All(cell => cell.Kind == AnalysisComparisonCellKind.Header)).Count());
        Assert.All(table.Rows, row => Assert.Equal(1, row.Cells[0].ColumnSpan));
        Assert.DoesNotContain(table.Rows.Skip(3).SelectMany(row => row.Cells), cell => cell.Kind == AnalysisComparisonCellKind.Header);
    }

    [Fact]
    public void Create_DistinguishesSkippedAndMissingResults() {
        var skipped = TestData.CreateResult("skipped");
        skipped.Tests[0].TestStatus = 1;
        var missing = TestData.CreateResult("missing");
        missing.Tests.Clear();
        var model = AnalysisService.BuildGeneratedModel([new() { Data = skipped }, new() { Data = missing }],
            [skipped.Id, missing.Id], new ApplicationSettings())!;

        var table = CreateTable(model);
        var row = Assert.Single(table.Rows.Where(row => row.Cells.Any(cell => cell.Kind == AnalysisComparisonCellKind.Skipped)));
        Assert.Equal("TestSkipped", row.Cells[1].Heading);
        Assert.Equal("-", row.Cells[2].Text);
        Assert.Null(row.Cells[1].ResultColor);
    }

    [Fact]
    public void Create_RespectsSkippedAndValidationSettings() {
        var first = TestData.CreateResult("first");
        first.Tests[0].TestStatus = 1;
        var settings = new ApplicationSettings { ShowFullySkippedTests = false, AnalysisValidationEnabled = false };
        var model = AnalysisService.BuildGeneratedModel([new() { Data = first }], [first.Id], settings)!;

        var table = CreateTable(model);
        Assert.DoesNotContain(table.Rows.SelectMany(row => row.Cells), cell => cell.Kind == AnalysisComparisonCellKind.TestHeader);
        Assert.Null(table.Validation);

        settings.AnalysisValidationEnabled = true;
        settings.AnalysisValidationDisplayMode = AnalysisValidationDisplayModeEnum.Always;
        Assert.True(CreateTable(model).Validation!.IsValid);
    }

    [Fact]
    public void Create_ValidationTargetsReferToDisplayedCells() {
        var first = TestData.CreateResult("first");
        var second = TestData.CreateResult("second");
        second.Tests[0].SubTests[0].Max += 1;

        var model = AnalysisService.BuildGeneratedModel([new() { Data = first }, new() { Data = second }], [first.Id, second.Id], new ApplicationSettings())!;
        var table = CreateTable(model);

        Assert.NotNull(table.Validation);
        Assert.False(table.Validation.IsValid);
        Assert.NotEmpty(table.Validation.Details);
        var targets = table.Rows.SelectMany(row => row.Cells).Select(cell => cell.TargetId).ToHashSet();
        Assert.All(table.Validation.Details, detail => Assert.Contains(detail.TargetId, targets));
    }

    private static AnalysisComparisonTable CreateTable(GeneratedModel model) => AnalysisComparisonTableService.Create(model, new TestStringLocalizer(), new TimeZoneService());
}
