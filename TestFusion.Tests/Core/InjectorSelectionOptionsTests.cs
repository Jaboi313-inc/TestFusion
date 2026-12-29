using TestFusion.Core.Helpers;
using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class InjectorSelectionOptionsTests {
    private static readonly DateTimeOffset Start = new(2026, 12, 21, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void GetOptions_OffersSamePartNumberAndTimeGroupInDisplayOrder() {
        var reports = CreateReports();
        var options = InjectorSelectionHelper.GetOptions(reports, new HashSet<string> { "a" }, 30);

        Assert.True(options.CanCompare);
        Assert.True(options.CanSelectAll);
        Assert.True(options.CanSelectTimeGroup);
        Assert.Equal(new[] { "c", "b", "a" }, options.SamePartNumber.Select(report => report.Id));
        Assert.Equal(new[] { "b", "a" }, options.SameTimeGroup.Select(report => report.Id));
    }

    [Fact]
    public void GetOptions_HidesTimeGroupWhenSelectionSpansGroups() {
        var options = InjectorSelectionHelper.GetOptions(CreateReports(), new HashSet<string> { "a", "c" }, 30);

        Assert.True(options.CanCompare);
        Assert.True(options.CanSelectAll);
        Assert.False(options.CanSelectTimeGroup);
        Assert.Equal(new[] { "c", "a" }, options.Selected.Select(report => report.Id));
    }

    [Fact]
    public void GetOptions_HidesCompletedActions() {
        var reports = CreateReports();
        var group = InjectorSelectionHelper.GetOptions(reports, new HashSet<string> { "a", "b" }, 30);
        Assert.True(group.CanSelectAll);
        Assert.False(group.CanSelectTimeGroup);

        var all = InjectorSelectionHelper.GetOptions(reports, new HashSet<string> { "a", "b", "c" }, 30);
        Assert.True(all.CanCompare);
        Assert.False(all.CanSelectAll);
        Assert.False(all.CanSelectTimeGroup);
    }

    [Fact]
    public void GetOptions_RejectsDifferentPartNumbersAndEmptySelection() {
        var reports = CreateReports();

        foreach (var selection in new[] { new HashSet<string>(), new HashSet<string> { "a", "d" }, new HashSet<string> { "missing" } }) {
            var options = InjectorSelectionHelper.GetOptions(reports, selection, 30);
            Assert.False(options.CanCompare);
            Assert.False(options.CanSelectAll);
            Assert.False(options.CanSelectTimeGroup);
        }
    }

    private static List<TestReportModel> CreateReports() => [
        new() { Id = "c", PartNumber = "PN-1", TimeOffTesting = Start.AddHours(2) },
        new() { Id = "b", PartNumber = "PN-1", TimeOffTesting = Start.AddMinutes(10) },
        new() { Id = "a", PartNumber = "PN-1", TimeOffTesting = Start },
        new() { Id = "d", PartNumber = "PN-2", TimeOffTesting = Start }
    ];
}
