using System.Text.Json;
using TestFusion.Core.Models.TestResult;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class TestOverviewServiceTests {
    [Fact]
    public void BuildDescriptionResourceOverview_IncludesObservedVariantsWithoutDuplicates() {
        var reports = new[] {
            CreateReport("Bosch", "iVM.01", "iVM.02", "iVM.12", "iVM.ST", "iVM.01 : SKIPPED", "iVM.02 : HP ERROR", "IVM.01", "iVM-VE.01", "iVM-VE.02", "iVM-aDF.01", "iVM-ST"),
            CreateReport("Denso", "P01.01"),
            CreateReport("Bosch", "P02.99")
        };
        var resources = TestOverviewService.BuildDescriptionResourceOverview(reports, new TestStringLocalizer());

        Assert.Equal(new[] { "iVM", "iVM-ST", "iVM.01", "iVM.02", "iVM.12", "iVM.ST" }, resources.Single(x => x.ResourceKey == "TestDescriptionIVM").TestNames);
        Assert.Equal(new[] { "iVM-VE", "iVM-VE.01", "iVM-VE.02" }, resources.Single(x => x.ResourceKey == "TestDescriptionIVMVE").TestNames);
        Assert.Equal(new[] { "iVM-aDF", "iVM-aDF.01" }, resources.Single(x => x.ResourceKey == "TestDescriptionIVMADF").TestNames);
        Assert.Equal(new[] { "P01", "P01.01", "P02", "P03" }, resources.Single(x => x.ResourceKey == "TestDescriptionDensoFullLoad").TestNames);
        Assert.DoesNotContain("P02.99", resources.SelectMany(x => x.TestNames));
    }

    [Fact]
    public void BuildDescriptionResourceOverview_WithoutReports_KeepsKnownMappings() {
        var resources = TestOverviewService.BuildDescriptionResourceOverview([], new TestStringLocalizer());

        Assert.Equal(new[] { "iVM" }, resources.Single(x => x.ResourceKey == "TestDescriptionIVM").TestNames);
        Assert.Equal(new[] { "iVM-VE" }, resources.Single(x => x.ResourceKey == "TestDescriptionIVMVE").TestNames);
    }

    private static string CreateReport(string brand, params string[] tests) {
        return JsonSerializer.Serialize(new TestResultModel {
            PartBrand = brand,
            Tests = tests.Select(name => new TestModel { TestName = name }).ToList()
        });
    }
}
