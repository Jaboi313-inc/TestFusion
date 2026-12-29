using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;
using TestFusion.Core.Models.ViewModels;
using static TestFusion.Core.Helpers.AnalysisHelper;

namespace TestFusion.Services.Services;

public static class TestOverviewService {
    public static List<DebugUniqueTestRow> BuildUniqueTestOverview(IEnumerable<string> reports, IStringLocalizer<SharedResource> localizer) {
        var observedTests = GetObservedTests(reports).Select(test => new {
            test.TestName,
            test.PartBrand,
            ExistsInDatabase = true
        });

        var knownTests = TestDescriptionResolver.GetKnownTests().Select(test => new {
            TestName = test.TestName,
            PartBrand = test.PartBrand ?? string.Empty,
            ExistsInDatabase = false
        });

        return observedTests.Concat(knownTests)
            .GroupBy(x => x.TestName, StringComparer.OrdinalIgnoreCase)
            .Select(group => {
                var descriptions = group
                    .Select(x => x.PartBrand)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(brand => TestDescriptionResolver.GetDescriptionKey(group.Key, brand))
                    .OfType<string>()
                    .Distinct(StringComparer.Ordinal)
                    .Select(key => localizer[key])
                    .Where(resource => !resource.ResourceNotFound && !string.IsNullOrWhiteSpace(resource.Value))
                    .Select(resource => resource.Value.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(description => description, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return new DebugUniqueTestRow(group.Key, descriptions.Count == 0 ? null : string.Join(" | ", descriptions), group.Any(x => x.ExistsInDatabase));
            })
            .OrderBy(x => x.TestName, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static IEnumerable<(string TestName, string PartBrand)> GetObservedTests(IEnumerable<string> reports) {
        return reports
            .Select(x => JsonSerializer.Deserialize<TestResultModel>(x))
            .OfType<TestResultModel>()
            .SelectMany(report => report.Tests.Select(test => (
                TestName: NormalizeTestName(test.TestName),
                PartBrand: report.PartBrand?.Trim() ?? string.Empty)))
            .Where(x => !string.IsNullOrWhiteSpace(x.TestName))
            .Distinct();
    }

    public static List<DebugDescriptionResourceRow> BuildDescriptionResourceOverview(IEnumerable<string> reports, IStringLocalizer<SharedResource> localizer, Action<string>? onMissingCulture = null) {
        var dutch = GetDescriptionResources(localizer, "nl-NL", onMissingCulture);
        var english = GetDescriptionResources(localizer, "en-US", onMissingCulture);
        var observedMappings = GetObservedTests(reports)
            .Select(test => (test.TestName, ResourceKey: TestDescriptionResolver.GetDescriptionKey(test.TestName, test.PartBrand)))
            .Where(x => x.ResourceKey != null)
            .Select(x => (x.TestName, ResourceKey: x.ResourceKey!));

        var mappings = TestDescriptionResolver.GetKnownDescriptionMappings()
            .Select(x => (x.TestName, x.ResourceKey))
            .Concat(observedMappings)
            .GroupBy(x => x.ResourceKey, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Select(x => x.TestName).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList(), StringComparer.Ordinal);

        return mappings.Keys.Concat(dutch.Keys).Concat(english.Keys)
            .Distinct(StringComparer.Ordinal)
            .OrderBy(x => x, StringComparer.Ordinal)
            .Select(key => new DebugDescriptionResourceRow(
                key,
                mappings.TryGetValue(key, out var tests) ? tests : new List<string>(),
                dutch.GetValueOrDefault(key),
                english.GetValueOrDefault(key)))
            .ToList();
    }

    private static Dictionary<string, string> GetDescriptionResources(IStringLocalizer<SharedResource> localizer, string cultureName, Action<string>? onMissingCulture) {
        var previousCulture = CultureInfo.CurrentUICulture;

        try {
            var culture = CultureInfo.GetCultureInfo(cultureName);
            CultureInfo.CurrentUICulture = culture;
            var resources = localizer is SelectedCultureStringLocalizer<SharedResource> selected
                ? selected.GetAllStrings(culture, includeParentCultures: false)
                : localizer.GetAllStrings(includeParentCultures: false);

            return resources.Where(x => x.Name.StartsWith("TestDescription", StringComparison.Ordinal) && !x.ResourceNotFound)
                .GroupBy(x => x.Name, StringComparer.Ordinal)
                .ToDictionary(x => x.Key, x => x.First().Value.Trim(), StringComparer.Ordinal);
        }
        catch (System.Resources.MissingManifestResourceException) {
            onMissingCulture?.Invoke(cultureName);
            return new Dictionary<string, string>(StringComparer.Ordinal);
        }
        finally {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    public static object CreateDescriptionResourcesExport(IReadOnlyList<DebugDescriptionResourceRow> resources) {
        return new {
            summary = new {
                total = resources.Count,
                unlinked = resources.Count(x => !x.IsLinked),
                missingDutch = resources.Count(x => !x.HasDutchDescription),
                missingEnglish = resources.Count(x => !x.HasEnglishDescription)
            },
            resources = resources.Select(x => new {
                resourceKey = x.ResourceKey,
                testNames = x.TestNames,
                dutchDescription = x.DutchDescription,
                englishDescription = x.EnglishDescription,
                isLinked = x.IsLinked,
                hasDutchDescription = x.HasDutchDescription,
                hasEnglishDescription = x.HasEnglishDescription,
                hasIssue = x.HasIssue
            }).ToList()
        };

    }

    public static List<string> GetTestNames(IEnumerable<DebugUniqueTestRow> tests) {
        return tests.Select(x => x.TestName).ToList();
    }

    public static List<TestDescriptionExportRow> GetTestDescriptions(IEnumerable<DebugUniqueTestRow> tests) {
        return tests.Select(x => new TestDescriptionExportRow(x.TestName, x.Description)).ToList();
    }
}
