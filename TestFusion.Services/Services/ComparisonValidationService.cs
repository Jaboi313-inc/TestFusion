using System.Globalization;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Models;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.TestResult;
using static TestFusion.Core.Helpers.AnalysisHelper;

namespace TestFusion.Services.Services;

public static class ComparisonValidationService {
    private static readonly ITimeZoneService _timeZoneService = new TimeZoneService();
    public sealed class ComparisonValidationDetail {
        public string Message { get; init; } = "";
        public string TargetId { get; init; } = "";
    }

    public sealed class ComparisonValidationResult {
        public List<string> Errors { get; } = new();
        public List<ComparisonValidationDetail> Details { get; } = new();
        public bool IsValid => Errors.Count == 0;
    }

    private sealed class ComparisonTestEntry {
        public TestResultViewModel Injector { get; init; } = null!;
        public TestModel Test { get; init; } = null!;
    }

    public static ComparisonValidationResult ValidateComparison(List<TestResultViewModel> injectors, IStringLocalizer<SharedResource> localizer, bool groupTestsByBaseName) {
        var result = new ComparisonValidationResult();

        if (injectors.Count <= 1) return result;

        var referenceInjector = injectors[0];

        var partNumberMismatches = injectors
            .Skip(1)
            .Where(injector => !ComparisonValueEquals(injector.Data.PartNumber, referenceInjector.Data.PartNumber))
            .ToList();

        if (partNumberMismatches.Count > 0)
        {
            result.Errors.Add(localizer["AnalysisValidationPartNumberMismatch"].Value + localizer["SymbolDot"].Value);

            foreach (var injector in partNumberMismatches)
            {
                result.Details.Add(new ComparisonValidationDetail
                {
                    TargetId = GetGeneralValidationTargetId(injector),
                    Message =
                        $"{GetInjectorComparisonName(injector)} — {localizer["InjectorPartNumber"]}: " +
                        $"{DisplayComparisonValue(referenceInjector.Data.PartNumber)} ≠ " +
                        $"{DisplayComparisonValue(injector.Data.PartNumber)}"
                });
            }
        }

        var partBrandMismatches = injectors
            .Skip(1)
            .Where(injector => !ComparisonValueEquals(injector.Data.PartBrand, referenceInjector.Data.PartBrand))
            .ToList();

        if (partBrandMismatches.Count > 0)
        {
            result.Errors.Add(localizer["AnalysisValidationBrandMismatch"].Value + localizer["SymbolDot"].Value);

            foreach (var injector in partBrandMismatches)
            {
                result.Details.Add(new ComparisonValidationDetail
                {
                    TargetId = GetGeneralValidationTargetId(injector),
                    Message =
                        $"{GetInjectorComparisonName(injector)} — {localizer["InjectorBrand"]}: " +
                        $"{DisplayComparisonValue(referenceInjector.Data.PartBrand)} ≠ " +
                        $"{DisplayComparisonValue(injector.Data.PartBrand)}"
                });
            }
        }

        var partTypeMismatches = injectors
            .Skip(1)
            .Where(injector => !ComparisonValueEquals(injector.Data.PartType, referenceInjector.Data.PartType))
            .ToList();

        if (partTypeMismatches.Count > 0)
        {
            result.Errors.Add(localizer["AnalysisValidationTypeMismatch"].Value + localizer["SymbolDot"].Value);

            foreach (var injector in partTypeMismatches)
            {
                result.Details.Add(new ComparisonValidationDetail
                {
                    TargetId = GetGeneralValidationTargetId(injector),
                    Message =
                        $"{GetInjectorComparisonName(injector)} — {localizer["InjectorType"]}: " +
                        $"{DisplayComparisonValue(referenceInjector.Data.PartType)} ≠ " +
                        $"{DisplayComparisonValue(injector.Data.PartType)}"
                });
            }
        }

        var allTestIds = injectors
            .SelectMany(injector => injector.Data.Tests)
            .Select(test => test.TestId)
            .Distinct()
            .OrderBy(testId => testId)
            .ToList();

        foreach (var testId in allTestIds)
        {
            var availableTests = injectors
                .Select(injector => new
                {
                    Injector = injector,
                    Test = injector.Data.Tests.FirstOrDefault(test => test.TestId == testId)
                })
                .ToList();

            var firstAvailableTest = availableTests.FirstOrDefault(entry => entry.Test != null)?.Test;

            if (firstAvailableTest == null) continue;

            var displayName = NormalizeTestName(firstAvailableTest.TestName, groupTestsByBaseName);

            var missingInjectors = availableTests
                .Where(entry => entry.Test == null)
                .Select(entry => entry.Injector)
                .ToList();

            if (missingInjectors.Count > 0)
            {
                result.Errors.Add(localizer["AnalysisValidationTestMissing", displayName].Value + localizer["SymbolDot"].Value);

                foreach (var injector in missingInjectors)
                {
                    result.Details.Add(new ComparisonValidationDetail
                    {
                        TargetId = GetValidationTargetId(testId, injector),
                        Message = $"{GetInjectorComparisonName(injector)} — {displayName} — {localizer["AnalysisValidationDetailTestMissing"]}"
                    });
                }

                continue;
            }

            var testsWithDefinition = availableTests
                .Where(entry => entry.Test != null && entry.Test.TestStatus != 1)
                .Select(entry => new ComparisonTestEntry
                {
                    Injector = entry.Injector,
                    Test = entry.Test!
                })
                .ToList();

            if (testsWithDefinition.Count <= 1) continue;

            var canonicalTestName = testsWithDefinition
                .Select(entry => NormalizeTestName(entry.Test.TestName, groupTestsByBaseName))
                .GroupBy(name => name, StringComparer.OrdinalIgnoreCase)
                .OrderByDescending(group => group.Count())
                .First()
                .Key;

            var testNameMismatches = testsWithDefinition
                .Where(entry => !ComparisonValueEquals(
                    NormalizeTestName(entry.Test.TestName, groupTestsByBaseName),
                    canonicalTestName))
                .ToList();

            if (testNameMismatches.Count > 0)
            {
                result.Errors.Add(localizer["AnalysisValidationTestNameMismatch", canonicalTestName].Value + localizer["SymbolDot"].Value);

                foreach (var entry in testNameMismatches)
                {
                    result.Details.Add(new ComparisonValidationDetail
                    {
                        TargetId = GetValidationTargetId(testId, entry.Injector),
                        Message =
                            $"{GetInjectorComparisonName(entry.Injector)} — " +
                            $"{canonicalTestName} — {localizer["AnalysisValidationDetailTestName"]}: " +
                            $"{DisplayComparisonValue(canonicalTestName)} ≠ " +
                            $"{DisplayComparisonValue(NormalizeTestName(entry.Test.TestName, groupTestsByBaseName))}"
                    });
                }
            }

            var knownTestTypeEntries = testsWithDefinition
                .Where(entry => !string.IsNullOrWhiteSpace(entry.Test.TestType))
                .ToList();

            if (knownTestTypeEntries.Count > 1)
            {
                var canonicalTestType = knownTestTypeEntries
                    .Select(entry => NormalizeComparisonValue(entry.Test.TestType))
                    .GroupBy(type => type, StringComparer.OrdinalIgnoreCase)
                    .OrderByDescending(group => group.Count())
                    .First()
                    .Key;

                var testTypeMismatches = knownTestTypeEntries
                    .Where(entry => !ComparisonValueEquals(entry.Test.TestType, canonicalTestType))
                    .ToList();

                if (testTypeMismatches.Count > 0)
                {
                    result.Errors.Add(localizer["AnalysisValidationTestTypeMismatch", canonicalTestName].Value + localizer["SymbolDot"].Value);

                    foreach (var entry in testTypeMismatches)
                    {
                        result.Details.Add(new ComparisonValidationDetail
                        {
                            TargetId = GetValidationTargetId(testId, entry.Injector),
                            Message =
                                $"{GetInjectorComparisonName(entry.Injector)} — " +
                                $"{canonicalTestName} — {localizer["TestType"]}: " +
                                $"{DisplayComparisonValue(canonicalTestType)} ≠ " +
                                $"{DisplayComparisonValue(entry.Test.TestType)}"
                        });
                    }
                }
            }

            var definitionGroups = testsWithDefinition
                .GroupBy(entry => GetSubTestDefinitionSignature(entry.Test))
                .OrderByDescending(group => group.Count())
                .ToList();

            if (definitionGroups.Count > 1)
            {
                result.Errors.Add(localizer["AnalysisValidationTestLimitsMismatch", canonicalTestName].Value + localizer["SymbolDot"].Value);

                var referenceDefinition = definitionGroups[0].First();

                foreach (var entry in definitionGroups.Skip(1).SelectMany(group => group))
                {
                    var differences = GetSubTestDefinitionDifferences(referenceDefinition.Test, entry.Test, localizer);

                    foreach (var difference in differences)
                    {
                        result.Details.Add(new ComparisonValidationDetail
                        {
                            TargetId = GetValidationTargetId(testId, entry.Injector),
                            Message = $"{GetInjectorComparisonName(entry.Injector)} — {canonicalTestName} — {difference}"
                        });
                    }
                }
            }
        }

        result.Details.Sort((left, right) => StringComparer.OrdinalIgnoreCase.Compare(left.Message, right.Message));

        return result;
    }

    private static string GetSubTestDefinitionSignature(TestModel test) {
        return string.Join(
            "||",
            test.SubTests
                .OrderBy(subTest => subTest.TankPosition)
                .ThenBy(subTest => NormalizeComparisonValue(subTest.TankName))
                .Select(subTest => string.Join(
                    "|",
                    subTest.TankPosition,
                    NormalizeComparisonValue(subTest.TankName),
                    subTest.Min.ToString(CultureInfo.InvariantCulture),
                    subTest.Max.ToString(CultureInfo.InvariantCulture),
                    subTest.BlueMin.ToString(CultureInfo.InvariantCulture),
                    subTest.BlueMax.ToString(CultureInfo.InvariantCulture),
                    subTest.YellowMin.ToString(CultureInfo.InvariantCulture),
                    subTest.YellowMax.ToString(CultureInfo.InvariantCulture),
                    subTest.TolBlue.ToString(CultureInfo.InvariantCulture),
                    NormalizeComparisonValue(subTest.ProcentMin),
                    NormalizeComparisonValue(subTest.ProcentMax),
                    NormalizeComparisonValue(subTest.ProcentText))));
    }

    private static List<string> GetSubTestDefinitionDifferences(TestModel referenceTest, TestModel otherTest, IStringLocalizer<SharedResource> localizer) {
        var differences = new List<string>();

        var positions = referenceTest.SubTests
            .Select(subTest => subTest.TankPosition)
            .Union(otherTest.SubTests.Select(subTest => subTest.TankPosition))
            .Distinct()
            .OrderBy(position => position)
            .ToList();

        foreach (var position in positions)
        {
            var referenceSubTests = referenceTest.SubTests
                .Where(subTest => subTest.TankPosition == position)
                .OrderBy(subTest => NormalizeComparisonValue(subTest.TankName))
                .ToList();

            var otherSubTests = otherTest.SubTests
                .Where(subTest => subTest.TankPosition == position)
                .OrderBy(subTest => NormalizeComparisonValue(subTest.TankName))
                .ToList();

            if (referenceSubTests.Count != otherSubTests.Count)
            {
                differences.Add(
                    $"{localizer["AnalysisValidationDetailTankPosition"]} {position} — {localizer["AnalysisValidationDetailTankCount"]}: " +
                    $"{referenceSubTests.Count} ≠ " +
                    $"{otherSubTests.Count}");

                continue;
            }

            for (var i = 0; i < referenceSubTests.Count; i++)
            {
                var reference = referenceSubTests[i];
                var other = otherSubTests[i];

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailTankName"],
                    DisplayComparisonValue(reference.TankName),
                    DisplayComparisonValue(other.TankName));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailMin"],
                    reference.Min.ToString(CultureInfo.CurrentCulture),
                    other.Min.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailMax"],
                    reference.Max.ToString(CultureInfo.CurrentCulture),
                    other.Max.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailBlueMin"],
                    reference.BlueMin.ToString(CultureInfo.CurrentCulture),
                    other.BlueMin.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailBlueMax"],
                    reference.BlueMax.ToString(CultureInfo.CurrentCulture),
                    other.BlueMax.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailYellowMin"],
                    reference.YellowMin.ToString(CultureInfo.CurrentCulture),
                    other.YellowMin.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailYellowMax"],
                    reference.YellowMax.ToString(CultureInfo.CurrentCulture),
                    other.YellowMax.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailTolBlue"],
                    reference.TolBlue.ToString(CultureInfo.CurrentCulture),
                    other.TolBlue.ToString(CultureInfo.CurrentCulture));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailPercentMin"],
                    DisplayComparisonValue(reference.ProcentMin),
                    DisplayComparisonValue(other.ProcentMin));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailPercentMax"],
                    DisplayComparisonValue(reference.ProcentMax),
                    DisplayComparisonValue(other.ProcentMax));

                AddDifference(
                    differences,
                    position,
                    localizer,
                    localizer["AnalysisValidationDetailPercentText"],
                    DisplayComparisonValue(reference.ProcentText),
                    DisplayComparisonValue(other.ProcentText));
            }
        }

        return differences;
    }

    private static void AddDifference(List<string> differences, int position, IStringLocalizer<SharedResource> localizer, string field, string referenceValue, string otherValue) {
        if (!string.Equals(referenceValue, otherValue, StringComparison.OrdinalIgnoreCase))
        {
            differences.Add(
                $"{localizer["AnalysisValidationDetailTankPosition"]} {position} — {field}: " +
                $"{referenceValue} ≠ {otherValue}");
        }
    }

    private static List<string> GetDistinctValues(IEnumerable<string?> values) {
        return values
            .Select(DisplayComparisonValue)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string DisplayComparisonValue(string? value) {
        var normalized = NormalizeComparisonValue(value);

        return string.IsNullOrWhiteSpace(normalized) ? "-" : normalized;
    }

    public static string GetInjectorComparisonName(TestResultViewModel injector) {
        var customerName = string.IsNullOrWhiteSpace(injector.Data.CustomerName) ? "-" : NormalizeComparisonValue(injector.Data.CustomerName);
        var dateTime = _timeZoneService.FormatForUser(injector.Data.TimeOffTesting, "dd-MM-yyyy HH:mm");

        return $"{customerName} - {dateTime}";
    }

    public static string GetGeneralValidationTargetId(TestResultViewModel injector) {
        return $"comparison-general-injector-{GetInjectorTargetKey(injector)}";
    }

    public static string GetValidationTargetId(int testId, TestResultViewModel injector) {
        return $"comparison-test-{testId}-injector-{GetInjectorTargetKey(injector)}";
    }

    private static string GetInjectorTargetKey(TestResultViewModel injector) {
        var rawValue = !string.IsNullOrWhiteSpace(injector.Data.Id)
            ? injector.Data.Id
            : $"{injector.Data.CustomerName}-{injector.Data.TimeOffTesting:yyyyMMddHHmmssfff}";

        return System.Text.RegularExpressions.Regex.Replace(rawValue, @"[^a-zA-Z0-9_-]", "-");
    }

    private static bool ComparisonValueEquals(string? first, string? second) {
        return string.Equals(
            NormalizeComparisonValue(first),
            NormalizeComparisonValue(second),
            StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeComparisonValue(string? value) {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;

        var withoutHtml = System.Text.RegularExpressions.Regex.Replace(value, "<.*?>", " ");
        var decoded = System.Net.WebUtility.HtmlDecode(withoutHtml);

        return System.Text.RegularExpressions.Regex.Replace(decoded, @"\s+", " ").Trim();
    }
}
