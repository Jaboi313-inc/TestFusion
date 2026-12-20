using TestFusion.Core.Models.TestResult;

namespace TestFusion.Core.Models.ViewModels;

public sealed record AnalysisCustomerGroupViewModel(List<TestResultViewModel> Injectors);
public sealed record AnalysisDisplayViewModel(List<AnalysisCustomerGroupViewModel> CustomerGroups, List<TestResultViewModel> OrderedInjectors, HashSet<int> CustomerSegmentStartIndexes, List<TestModel> DisplayTests) {
    public string? PartBrand => OrderedInjectors.FirstOrDefault()?.Data.PartBrand;
}

public sealed record AnalysisTestDisplayViewModel(TestModel Test, string Key, string? DescriptionKey, List<TestCellModel?> InjectorTests, List<SubTestModel> Tanks) {
    public bool HasAnyNonSkippedTest => InjectorTests.Any(test => test != null && !test.IsSkipped);
}

public sealed record AnalysisTankCellViewModel(TestCellModel? InjectorTest, TestModel? ActualTest, SubTestModel? ActualSubTest, SubTestModel? Result) {
    public bool IsSkipped => InjectorTest?.IsSkipped == true;
    public bool HasResults => InjectorTest != null && !IsSkipped && Result?.Results is { Count: > 0 };
}
