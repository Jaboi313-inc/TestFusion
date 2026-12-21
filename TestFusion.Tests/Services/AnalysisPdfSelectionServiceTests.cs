using TestFusion.Core.Models;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Core.Models.TestResult;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class AnalysisPdfSelectionServiceTests {
    [Theory]
    [InlineData(5, false, false)]
    [InlineData(6, false, true)]
    [InlineData(1, true, true)]
    [InlineData(2, true, true)]
    [InlineData(3, true, true)]
    [InlineData(4, true, true)]
    [InlineData(7, true, true)]
    [InlineData(8, true, true)]
    [InlineData(0, false, false)]
    public void Create_UsesSharedResultSelectionRules(int resultColor, bool isRed, bool isGreenOrWorse) {
        var model = TestData.CreateGeneratedModel();
        model.Injectors[0].Data.Tests[0].SubTests[0].ResultColor = resultColor;

        var row = Assert.Single(CreateSelection(model));
        var indicator = Assert.Single(Assert.Single(Assert.Single(row.CustomerGroups).Injectors).Indicators);

        Assert.Equal(resultColor, indicator.ResultColor);
        Assert.Equal(isRed, row.HasRedResult);
        Assert.Equal(isGreenOrWorse, row.HasGreenOrWorse);
        Assert.False(indicator.IsSkipped);
    }

    [Fact]
    public void Create_GroupsInjectorsAndDistinguishesSkippedMissingAndEmptyResults() {
        var valid = TestData.CreateResult("valid");
        var skipped = TestData.CreateResult("skipped");
        skipped.Tests[0].TestStatus = 1;
        var missing = TestData.CreateResult("missing");
        missing.Tests.Clear();
        var empty = TestData.CreateResult("empty");
        empty.CustomerName = "Other customer";
        empty.Tests[0].SubTests[0].Results.Clear();
        empty.Tests[0].SubTests[0].ResultColor = 1;

        var model = AnalysisService.BuildGeneratedModel([new() { Data = valid }, new() { Data = skipped }, new() { Data = missing }, new() { Data = empty }],
            [valid.Id, skipped.Id, missing.Id, empty.Id], new ApplicationSettings())!;

        var row = Assert.Single(CreateSelection(model));
        Assert.Equal(2, row.CustomerGroups.Count);
        Assert.Equal(3, row.CustomerGroups[0].Injectors.Count);
        var indicators = row.CustomerGroups.SelectMany(group => group.Injectors).Select(injector => Assert.Single(injector.Indicators)).ToList();

        Assert.Equal(6, indicators[0].ResultColor);
        Assert.True(indicators[1].IsSkipped);
        Assert.Null(indicators[1].ResultColor);
        Assert.False(indicators[2].IsSkipped);
        Assert.Null(indicators[2].ResultColor);
        Assert.False(indicators[3].IsSkipped);
        Assert.Null(indicators[3].ResultColor);
        Assert.False(row.HasRedResult);
        Assert.True(row.HasGreenOrWorse);
        Assert.Equal(ComparisonValidationService.GetValidationTargetId(valid.Tests[0].TestId, model.Injectors[0]), indicators[0].TargetId);
    }

    [Fact]
    public void Create_UsesOnlyDisplayedTestsAndNormalizesKeys() {
        var report = TestData.CreateResult("first");
        report.Tests[0].TestName = "Leak test : HP ERROR";
        report.Tests.Add(new TestModel { TestId = 11, TestName = "Warm Up : SKIPPED", TestStatus = 1, TestType = "" });
        var settings = new ApplicationSettings { ShowFullySkippedTests = false, GroupTestsByBaseName = true };
        var model = AnalysisService.BuildGeneratedModel([new() { Data = report }], [report.Id], settings)!;

        var row = Assert.Single(CreateSelection(model));
        Assert.Equal("Leak test", row.Key);

        settings.ShowFullySkippedTests = true;
        var skipped = Assert.Single(CreateSelection(model).Where(item => item.Key == "Warm Up"));
        var indicator = Assert.Single(Assert.Single(Assert.Single(skipped.CustomerGroups).Injectors).Indicators);
        Assert.True(indicator.IsSkipped);
        Assert.False(skipped.HasGreenOrWorse);
    }

    [Fact]
    public void Create_OrdersTankIndicatorsAndIgnoresResultsFromSkippedVariants() {
        var report = TestData.CreateResult("first");
        var test = report.Tests[0];
        test.SubTests[0].TankPosition = 2;
        test.SubTests[0].ResultColor = 5;
        test.SubTests.Add(new SubTestModel { TankName = "Tank 0", TankPosition = 1, ResultColor = 6, Results = [1] });
        report.Tests.Insert(0, new TestModel {
            TestId = 11, TestName = "Leak test : SKIPPED", TestStatus = 1,
            SubTests = [new SubTestModel { TankName = "Tank 1", ResultColor = 1, Results = [1] }]
        });
        var model = AnalysisService.BuildGeneratedModel([new() { Data = report }], [report.Id], new ApplicationSettings())!;

        var row = Assert.Single(CreateSelection(model));
        var indicators = Assert.Single(Assert.Single(row.CustomerGroups).Injectors).Indicators;
        Assert.Equal(new int?[] { 6, 5 }, indicators.Select(indicator => indicator.ResultColor));
        Assert.False(row.HasRedResult);
    }

    private static IReadOnlyList<PdfTestSelectionItem> CreateSelection(GeneratedModel model) =>
        AnalysisPdfSelectionService.Create(model, AnalysisDisplayService.Create(model), new TestStringLocalizer());
}
