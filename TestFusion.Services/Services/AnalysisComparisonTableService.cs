using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Enums;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Core.Models.TestResult;

namespace TestFusion.Services.Services;

public static class AnalysisComparisonTableService {
    public static AnalysisComparisonTable Create(GeneratedModel model, IStringLocalizer<SharedResource> localizer, ITimeZoneService timeZoneService) {
        var display = AnalysisDisplayService.Create(model);
        var injectors = display.OrderedInjectors;
        if (injectors.Count == 0) {
            return new AnalysisComparisonTable(0, [], null);
        }

        string Field(string key, string? value) => $"{localizer[key]}: {AnalysisHelper.RemoveHtml(value)}";
        var rows = new List<AnalysisComparisonRow>();
        var first = injectors[0].Data;
        var customerRow = new List<AnalysisComparisonCell> {
            new(string.Join("\n", Field("InjectorPartNumber", first.PartNumber), Field("InjectorBrand", first.PartBrand), Field("InjectorType", first.PartType)),
                $"{localizer["Injector"]}:", Kind: AnalysisComparisonCellKind.Header)
        };

        foreach (var group in display.CustomerGroups) {
            var customer = group.Injectors[0].Data;
            var fields = new List<string> { Field("CustomerName", customer.CustomerName) };
            if (!string.IsNullOrWhiteSpace(customer.CustomerPhone)) { fields.Add(Field("CustomerPhoneNumber", customer.CustomerPhone)); }
            if (!string.IsNullOrWhiteSpace(customer.CustomerMail)) { fields.Add(Field("CustomerMail", customer.CustomerMail)); }
            if (!string.IsNullOrWhiteSpace(customer.CustomerNotes)) { fields.Add(Field("CustomerNote", customer.CustomerNotes)); }

            customerRow.Add(new AnalysisComparisonCell(string.Join("\n", fields), $"{localizer["Customer"]}:", group.Injectors.Count,
                AnalysisComparisonCellKind.Header, StartsCustomerGroup: true));
        }

        rows.Add(new AnalysisComparisonRow(customerRow));

        void AddRow(AnalysisComparisonCell heading, Func<TestResultViewModel, int, AnalysisComparisonCell> createCell) {
            var cells = new List<AnalysisComparisonCell> { heading };
            cells.AddRange(injectors.Select((injector, index) => createCell(injector, index) with { StartsCustomerGroup = display.CustomerSegmentStartIndexes.Contains(index) }));
            rows.Add(new AnalysisComparisonRow(cells));
        }

        AddRow(new AnalysisComparisonCell(string.Join("\n", $"{localizer["InjectorTimeOffTesting"]}:", $"{localizer["InjectorSerialNumber"]}:", $"{localizer["InjectorNote"]}:"), Kind: AnalysisComparisonCellKind.Header),
            (injector, _) => new AnalysisComparisonCell(string.Join("\n", timeZoneService.FormatForUser(injector.Data.TimeOffTesting), AnalysisHelper.RemoveHtml(injector.Data.InjectorSerialNumber), AnalysisHelper.RemoveHtml(injector.Data.TestNotes)),
                Kind: AnalysisComparisonCellKind.Header, TargetId: ComparisonValidationService.GetGeneralValidationTargetId(injector)));

        AddRow(new AnalysisComparisonCell(Heading: localizer["TestTestNameAndTank"], Kind: AnalysisComparisonCellKind.Header),
            (_, _) => new AnalysisComparisonCell(Kind: AnalysisComparisonCellKind.Header));

        var groupByBaseName = model.Settings.GroupTestsByBaseName;
        foreach (var test in display.DisplayTests) {
            var testDisplay = AnalysisDisplayService.CreateTest(test, injectors, groupByBaseName);
            var description = testDisplay.DescriptionKey == null ? null : localizer[testDisplay.DescriptionKey];
            var descriptionText = description == null || description.ResourceNotFound ? null : description.Value + localizer["SymbolDot"].Value;
            var testText = Field("TestType", string.IsNullOrWhiteSpace(test.TestType) ? "-" : test.TestType);
            if (model.Settings.ShowTestDescriptions && descriptionText != null) {
                testText += "\n" + descriptionText;
            }

            AddRow(new AnalysisComparisonCell(testText, testDisplay.Key, Kind: AnalysisComparisonCellKind.TestHeader, Description: model.Settings.ShowTestDescriptions ? null : descriptionText),
                (injector, _) => new AnalysisComparisonCell(Kind: AnalysisComparisonCellKind.TestHeader, TargetId: ComparisonValidationService.GetValidationTargetId(test.TestId, injector)));

            if (!testDisplay.HasAnyNonSkippedTest) {
                AddRow(new AnalysisComparisonCell(), (_, index) => testDisplay.InjectorTests[index]?.IsSkipped == true ? Skipped(localizer) : new AnalysisComparisonCell("-"));
                continue;
            }

            AddRow(new AnalysisComparisonCell($"{localizer["TestResponseTime"]}:"), (_, index) => {
                var cell = testDisplay.InjectorTests[index];
                return new AnalysisComparisonCell(cell == null || cell.IsSkipped ? "-" : $"{cell.Response} {localizer["SecondIndicator"]}");
            });

            foreach (var tank in testDisplay.Tanks) {
                var (target, tolerance) = TestResultHelper.GetLimit(tank.Min, tank.Max);
                var tankText = string.Join("\n", $"{localizer["TestMin"]}: {tank.Min}", $"{localizer["TestMax"]}: {tank.Max}", $"{localizer["TestLimit"]}: {target} +/- {tolerance}");
                AddRow(new AnalysisComparisonCell(tankText, tank.TankName), (injector, _) => {
                    var cell = AnalysisDisplayService.CreateTankCell(injector, test, tank, testDisplay.Key, groupByBaseName);
                    if (cell.IsSkipped) { return Skipped(localizer); }
                    if (!cell.HasResults || cell.Result == null) { return new AnalysisComparisonCell("-"); }

                    var sub = cell.Result;
                    var (min, average, max) = TestResultHelper.GetStatistics(sub.Results);
                    var text = string.Join("\n", $"{localizer["TestMin"]}: {min:0.0} {sub.ResultMin}", $"{localizer["TestAvg"]}: {average:0.0} {sub.ResultAverage}",
                        $"{localizer["TestMax"]}: {max:0.0} {sub.ResultMax}", "", $"{localizer["TestResults"]}: {string.Join(" | ", sub.Results.Select(value => value.ToString("0.0")))}");
                    if (model.Settings.ShowDebugInformation && cell.ActualTest != null && cell.ActualSubTest != null) {
                        text = FormatDebugInformation(cell.ActualTest, cell.ActualSubTest) + "\n\n" + text;
                    }
                    return new AnalysisComparisonCell(text, ResultColor: sub.ResultColor);
                });
            }
        }

        return new AnalysisComparisonTable(injectors.Count, rows, CreateValidation(model, localizer));
    }

    private static string FormatDebugInformation(TestModel test, SubTestModel tank) {
        var (target, tolerance) = TestResultHelper.GetLimit(tank.Min, tank.Max);
        return string.Join("\n", "DEBUG", $"TestId: {test.TestId}", $"TestName: {test.TestName}", $"TestType: {test.TestType}", $"Tank: {tank.TankName}",
            $"Position: {tank.TankPosition}", $"Min: {tank.Min}", $"Max: {tank.Max}", $"Limit: {target} +/- {tolerance}",
            $"BlueMin: {tank.BlueMin}", $"BlueMax: {tank.BlueMax}", $"YellowMin: {tank.YellowMin}", $"YellowMax: {tank.YellowMax}",
            $"TolBlue: {tank.TolBlue}", $"ProcentMin: {tank.ProcentMin}", $"ProcentMax: {tank.ProcentMax}", $"ProcentText: {tank.ProcentText}");
    }

    private static AnalysisComparisonCell Skipped(IStringLocalizer<SharedResource> localizer) => new(Heading: localizer["TestSkipped"], Kind: AnalysisComparisonCellKind.Skipped);

    private static AnalysisComparisonValidation? CreateValidation(GeneratedModel model, IStringLocalizer<SharedResource> localizer) {
        if (!model.Settings.AnalysisValidationEnabled) { return null; }

        var validation = ComparisonValidationService.ValidateComparison(model.Injectors, localizer, model.Settings.GroupTestsByBaseName);
        if (validation.IsValid && model.Settings.AnalysisValidationDisplayMode != AnalysisValidationDisplayModeEnum.Always) { return null; }

        var title = localizer[validation.IsValid ? "AnalysisValidationSuccessTitle" : "AnalysisValidationErrorTitle"];
        var message = localizer[validation.IsValid ? "AnalysisValidationSuccess" : "AnalysisValidationAccuracyWarning"].Value + localizer["SymbolDot"].Value;

        return new AnalysisComparisonValidation(validation.IsValid, title, message, validation.Errors, validation.Details.Select(detail => new AnalysisComparisonDetail(detail.Message, detail.TargetId)).ToList());
    }
}
