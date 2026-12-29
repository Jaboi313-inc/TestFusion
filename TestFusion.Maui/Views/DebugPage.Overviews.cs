using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Services.Services;

namespace TestFusion.Maui.Views;

public partial class DebugPage {
    private void BuildTests() {
        TestsSection.Children.Clear();
        HeadingFor(TestsSection, "DebugUniqueTests", "DebugTestDescriptionOverviewHelp");

        var tests = Block(TestsSection);
        HeadingFor(tests, "DebugTestDescriptionOverview", null, 16);
        var statistics = TestOverviewStatistics.Create(_model.UniqueTests);
        tests.Children.Add(TextLabel(T("DebugTestDescriptionTotal", statistics.Total)));
        tests.Children.Add(TextLabel(T("DebugTestDescriptionsPresent", statistics.Present), color: Success));
        tests.Children.Add(TextLabel(T("DebugTestDescriptionsMissing", statistics.Missing), color: statistics.Missing > 0 ? Error : Success));
        tests.Children.Add(TextLabel(T("DebugTestsSeenCount", statistics.Seen)));
        tests.Children.Add(TextLabel(T("DebugTestsNotSeenCount", statistics.NotSeen), color: statistics.NotSeen > 0 ? Warning : Success));

        var allTests = _model.UniqueTests;
        Actions(tests,
            ButtonFor("DebugDownloadUniqueTests", () => ExportAsync("unique-tests.json", () => JsonHelper.SerializeIndented(TestOverviewService.GetTestNames(allTests)))),
            ButtonFor("DebugDownloadTestDescriptions", () => ExportAsync("test-descriptions.json", () => JsonHelper.SerializeIndented(TestOverviewService.GetTestDescriptions(allTests)))),
            ButtonFor("DebugDownloadTestDescriptionsPdf", () => ExportAsync($"test-descriptions-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf", () => PDFService.GenerateTestDescriptions(allTests, _localizer))));

        var testTable = Block(TestsSection);
        var selectedFilter = _model.MissingOnly ? 1 : _model.NotSeenOnly ? 2 : 0;
        var filterTexts = new[] { $"{T("All")} ({statistics.Total})", $"{T("DebugTestDescriptionsOnlyMissing")} ({statistics.Missing})", $"{T("DebugTestsOnlyNotSeen")} ({statistics.NotSeen})" };
        var buttons = filterTexts.Select(text => new Button { Text = text }).ToArray();
        Actions(testTable, buttons);
        var rows = new VerticalStackLayout { Spacing = 6 };
        testTable.Children.Add(rows);

        double[] testWidths = [1.2, 3.2, 1.2, 1.2];
        void RenderTests() {
            _model.MissingOnly = selectedFilter == 1;
            _model.NotSeenOnly = selectedFilter == 2;
            for (var index = 0; index < buttons.Length; index++) {
                buttons[index].Style = (Style)Application.Current!.Resources[index == selectedFilter ? "PrimaryButton" : "SecondaryButton"];
            }
            var filtered = TestOverviewStatistics.Filter(allTests, _model.MissingOnly, _model.NotSeenOnly);
            PagedRows(rows, filtered, test => TableRow(testWidths,
                TextLabel(test.TestName, true),
                TextLabel(test.Description ?? "—"),
                TableStatus(T(test.HasDescription ? "DebugTestDescriptionPresent" : "DebugTestDescriptionMissing"), test.HasDescription ? Success : Error, Color.FromArgb(test.HasDescription ? "#D4EDDA" : "#F8D7DA")),
                TableStatus(T(test.ExistsInDatabase ? "DebugTestSeen" : "DebugTestNotSeen"), test.ExistsInDatabase ? Success : Warning, Color.FromArgb(test.ExistsInDatabase ? "#D4EDDA" : "#FFF3CD"))),
                header: TableRow(testWidths, TextLabel(T("DebugTestDescriptionName"), true), TextLabel(T("DebugTestDescriptionText"), true),
                    TextLabel(T("DebugTestDescriptionStatus"), true), TextLabel(T("DebugTestsDatabaseStatus"), true)));
        }
        for (var index = 0; index < buttons.Length; index++) {
            var next = index;
            buttons[index].Clicked += (_, _) => { if (CanUpdateView) { selectedFilter = next; RenderTests(); } };
        }
        RenderTests();

        var resources = Block(TestsSection);
        HeadingFor(resources, "DebugDescriptionResources", "DebugDescriptionResourcesHelp", 16);
        var allResources = _model.DescriptionResources;
        var resourceStats = DescriptionResourceStatistics.Create(allResources);
        resources.Children.Add(TextLabel(T("DebugDescriptionResourcesTotal", resourceStats.Total)));
        resources.Children.Add(TextLabel(T("DebugDescriptionResourcesUnlinked", resourceStats.Unlinked), color: resourceStats.Unlinked > 0 ? Warning : Success));
        resources.Children.Add(TextLabel(T("DebugDescriptionResourcesMissingDutch", resourceStats.MissingDutch), color: resourceStats.MissingDutch > 0 ? Error : Success));
        resources.Children.Add(TextLabel(T("DebugDescriptionResourcesMissingEnglish", resourceStats.MissingEnglish), color: resourceStats.MissingEnglish > 0 ? Error : Success));
        Actions(resources,
            ButtonFor("DebugDownloadDescriptionResourcesJson", () => ExportAsync("description-resources.json", () => JsonHelper.SerializeIndented(TestOverviewService.CreateDescriptionResourcesExport(allResources)))),
            ButtonFor("DebugDownloadDescriptionResourcesPdf", () => ExportAsync($"description-resources-{DateTime.Now:yyyy-MM-dd-HHmm}.pdf", () => PDFService.GenerateDescriptionResources(allResources, _localizer))));
        var resourceRows = new VerticalStackLayout { Spacing = 3 };
        resources.Children.Add(resourceRows);
        double[] resourceWidths = [1.5, 1.2, 2.2, 2.2, 1.1];
        PagedRows(resourceRows, allResources, resource => TableRow(resourceWidths,
            TextLabel(resource.ResourceKey),
            TextLabel(resource.IsLinked ? string.Join(", ", resource.TestNames) : T("DebugDescriptionResourceUnlinked")),
            TextLabel(resource.HasDutchDescription ? resource.DutchDescription! : T("DebugTestDescriptionMissing"), color: resource.HasDutchDescription ? null : Error),
            TextLabel(resource.HasEnglishDescription ? resource.EnglishDescription! : T("DebugTestDescriptionMissing"), color: resource.HasEnglishDescription ? null : Error),
            TableStatus(T(resource.HasIssue ? "DebugDescriptionResourceIssue" : "DebugDescriptionResourceComplete"), resource.HasIssue ? Warning : Success, Color.FromArgb(resource.HasIssue ? "#FFF3CD" : "#D4EDDA"))),
            pageSize: 10, header: TableRow(resourceWidths, TextLabel(T("DebugDescriptionResourceKey"), true), TextLabel(T("DebugDescriptionResourceTests"), true),
                TextLabel(T("DebugDescriptionResourceDutch"), true), TextLabel(T("DebugDescriptionResourceEnglish"), true), TextLabel(T("DebugTestDescriptionStatus"), true)));
    }
}
