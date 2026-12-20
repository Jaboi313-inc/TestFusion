using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;
using static TestFusion.Core.Helpers.AnalysisHelper;

namespace TestFusion.Services.Services;

public static class AnalysisService {
    public static GeneratedModel? BuildGeneratedModel(List<TestResultViewModel> injectors, List<string> selectedIds, ApplicationSettings settings) {
        if (injectors.Count == 0) { return null; }
        if (!HaveSamePartNumber(injectors)) {
            return null;
        }

        var allTests = injectors
            .SelectMany(x => x.Data.Tests)
            .GroupBy(x => NormalizeTestName(x.TestName, settings.GroupTestsByBaseName))
            .Select(g => {
                var firstValid = g.FirstOrDefault(x => x.TestStatus != 1) ?? g.First();

                return new TestModel {
                    TestId = firstValid.TestId,
                    TestName = NormalizeTestName(firstValid.TestName, settings.GroupTestsByBaseName),
                    TestOrder = firstValid.TestOrder,
                    TestStatus = firstValid.TestStatus,
                    TestTime = firstValid.TestTime,
                    TestType = firstValid.TestType,
                    TestResponseTime = firstValid.TestResponseTime,
                    SubTests = firstValid.SubTests ?? new()
                };
            })
            .OrderBy(x => x.TestOrder)
            .ToList();

        foreach (var injector in injectors) {
            injector.NormalizedTests = injector.Data.Tests
                .GroupBy(x => NormalizeTestName(x.TestName, settings.GroupTestsByBaseName))
                .Select(g => {
                    var firstValid = g.FirstOrDefault(x => x.TestStatus != 1) ?? g.First();

                    return new TestCellModel {
                        TestId = firstValid.TestId,
                        TestName = NormalizeTestName(firstValid.TestName, settings.GroupTestsByBaseName),
                        Exists = true,
                        IsSkipped = firstValid.TestStatus == 1,
                        Status = firstValid.TestStatus,
                        Time = firstValid.TestTime,
                        Response = firstValid.TestResponseTime.ToString(),
                        SubTests = firstValid.SubTests ?? new()
                    };
                })
                .OrderBy(x => x.TestName)
                .ToList();
        }

        var model = new GeneratedModel {
            Injectors = injectors,
            AllTests = allTests,
            SelectedIds = selectedIds,
            Settings = settings
        };

        return model;
    }
    public static bool HaveSamePartNumber(IEnumerable<TestResultViewModel> injectors) {
        return InjectorSelectionHelper.HaveSamePartNumber(injectors.Select(x => x.Data.PartNumber));
    }
}
