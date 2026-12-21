using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;
using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Services.Services;

public static class AnalysisPdfSelectionService {
    public static IReadOnlyList<PdfTestSelectionItem> Create(GeneratedModel model, AnalysisDisplayViewModel display, IStringLocalizer<SharedResource> localizer) {
        var groupByBaseName = model.Settings.GroupTestsByBaseName;

        return display.DisplayTests.Select(test => {
            var key = AnalysisHelper.NormalizeTestName(test.TestName, groupByBaseName);
            var tanks = AnalysisHelper.GetTankDefinitions(display.OrderedInjectors, key, groupByBaseName)
                .OrderBy(tank => tank.TankPosition).ThenBy(tank => tank.TankName).ToList();

            var groups = display.CustomerGroups.Select(group => {
                var name = group.Injectors[0].Data.CustomerName;
                var injectors = group.Injectors.Select(injector => CreateInjector(injector, test.TestId, key, tanks, groupByBaseName, localizer)).ToList();
                return new PdfTestSelectionCustomerGroup(string.IsNullOrWhiteSpace(name) ? "-" : name, injectors);
            }).ToList();

            return new PdfTestSelectionItem(test.TestId, key, groups);
        }).ToList();
    }

    private static PdfTestSelectionInjector CreateInjector(TestResultViewModel injector, int testId, string key, IReadOnlyList<SubTestModel> tanks, bool groupByBaseName, IStringLocalizer<SharedResource> localizer) {
        var matches = AnalysisHelper.GetMatchingTests(injector, key, groupByBaseName).ToList();
        var isSkipped = matches.Count > 0 && matches.All(test => test.TestStatus == 1);
        var title = ComparisonValidationService.GetInjectorComparisonName(injector);
        var target = ComparisonValidationService.GetValidationTargetId(testId, injector);

        PdfTestResultIndicator CreateIndicator(SubTestModel? tank) {
            var result = tank == null || isSkipped ? null : matches.Where(test => test.TestStatus != 1)
                .SelectMany(test => test.SubTests ?? []).FirstOrDefault(subTest => subTest.TankName == tank.TankName);
            int? color = result?.Results is { Count: > 0 } ? result.ResultColor : null;
            var description = tank == null ? $"{key} - {title}" : $"{key} - {title} - {tank.TankName}";

            if (color == null) {
                description += $" - {localizer[isSkipped ? "TestSkipped" : "TestNoResults"]}{localizer["SymbolDot"]}";
            }

            return new PdfTestResultIndicator(description, target, color, isSkipped);
        }

        var indicators = tanks.Count == 0 ? new List<PdfTestResultIndicator> { CreateIndicator(null) } : tanks.Select(CreateIndicator).ToList();
        return new PdfTestSelectionInjector(title, indicators);
    }
}
