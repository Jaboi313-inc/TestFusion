using TestFusion.Core.Helpers;
using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class InjectorOverviewSortHelperTests {
    [Fact]
    public void Sort_ByPartNumber_UsesSharedComparer() {
        TestReportModel[] reports = [
            new() { Id = "1", PartNumber = "#2" },
            new() { Id = "2", PartNumber = "B" },
            new() { Id = "3", PartNumber = "9" }
        ];

        var sorted = InjectorOverviewSortHelper.Sort(reports, new("partnumber", "InjectorPartNumber"));

        Assert.Equal(new[] { "3", "2", "1" }, sorted.Select(report => report.Id));
    }

    [Fact]
    public void Sort_ByDate_UsesActualDateInDescendingOrder() {
        TestReportModel[] reports = [
            new() { Id = "1", TimeOffTesting = new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero) },
            new() { Id = "2", TimeOffTesting = new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero) }
        ];

        var sorted = InjectorOverviewSortHelper.Sort(reports, new("datetime", "InjectorDateTime"), true);

        Assert.Equal(new[] { "2", "1" }, sorted.Select(report => report.Id));
    }

    [Fact]
    public void Sort_ByText_OrdersNumbersNaturally() {
        TestReportModel[] reports = [
            new() { Id = "1", PartType = "Type 10" },
            new() { Id = "2", PartType = "Type 2" }
        ];

        var sorted = InjectorOverviewSortHelper.Sort(reports, new("type", "InjectorType"));

        Assert.Equal(new[] { "2", "1" }, sorted.Select(report => report.Id));
    }

    [Fact]
    public void Sort_WithoutColumn_PreservesOriginalOrder() {
        TestReportModel[] reports = [new() { Id = "2" }, new() { Id = "1" }];

        Assert.Equal(reports, InjectorOverviewSortHelper.Sort(reports, null));
    }
}
