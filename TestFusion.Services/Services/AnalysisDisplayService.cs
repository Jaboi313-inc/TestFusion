using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;
using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Services.Services;

public static class AnalysisDisplayService {
    public static AnalysisDisplayViewModel Create(GeneratedModel model, IReadOnlyCollection<string>? selectedTests = null) {
        var groups = AnalysisHelper.GroupInjectorsByCustomer(model).Select(group => new AnalysisCustomerGroupViewModel(group.Select(index => model.Injectors[index]).ToList())).ToList();
        var starts = new HashSet<int>();
        var index = 0;
        foreach (var group in groups) {
            starts.Add(index);
            index += group.Injectors.Count;
        }
        return new AnalysisDisplayViewModel(groups, groups.SelectMany(group => group.Injectors).ToList(), starts, AnalysisHelper.GetDisplayTests(model, selectedTests));
    }

    public static AnalysisTestDisplayViewModel CreateTest(TestModel test, List<TestResultViewModel> injectors, bool groupByBaseName) {
        var key = AnalysisHelper.NormalizeTestName(test.TestName, groupByBaseName);
        var descriptionKey = TestDescriptionResolver.GetDescriptionKey(key, injectors.FirstOrDefault()?.Data.PartBrand);
        return new AnalysisTestDisplayViewModel(test, key, descriptionKey, injectors.Select(injector => AnalysisHelper.FindNormalizedTest(injector, key, groupByBaseName)).ToList(), AnalysisHelper.GetTankDefinitions(injectors, key, groupByBaseName));
    }
    public static AnalysisTankCellViewModel CreateTankCell(TestResultViewModel injector, TestModel test, SubTestModel tank, string testKey, bool groupByBaseName) {
        var injectorTest = AnalysisHelper.FindNormalizedTest(injector, testKey, groupByBaseName);
        var actualTest = injector.Data.Tests.FirstOrDefault(t => t.TestId == test.TestId);
        var actualSubTest = actualTest?.SubTests?.FirstOrDefault(s => s.TankPosition == tank.TankPosition && s.TankName == tank.TankName);
        var result = AnalysisHelper.FindTankResult(injector, testKey, tank.TankName, groupByBaseName);
        return new AnalysisTankCellViewModel(injectorTest, actualTest, actualSubTest, result);
    }
}
