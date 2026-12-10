using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Models;
using TestFusion.Data.Repositories;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class SharedWorkflowTests {
    [Fact]
    public async Task ReportList_UsesRequestedLimitAndReturnsNewestFirst() {
        await using var db = TestData.CreateInMemoryContext();
        var start = DateTimeOffset.UtcNow;
        db.TestReports.AddRange(Enumerable.Range(1, 60).Select(i => TestData.CreateReport(i.ToString(), time: start.AddMinutes(i))));
        await db.SaveChangesAsync();
        var reports = new TestReportService(new TestReportRepository(db, new TimeZoneService()));
        var result = await reports.GetReportListAsync(new TestReportFilter(), requestedLimit: 25);
        Assert.True(result.RequestedLimitAccepted);
        Assert.Equal(60, result.TotalCount);
        Assert.Equal(25, result.Reports.Count);
        Assert.Equal("60", result.Reports[0].Id);
    }

    [Fact]
    public async Task AnalysisWorkflow_UsesTemporaryReportsWithoutDatabaseWrites() {
        await using var db = TestData.CreateInMemoryContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var store = new TemporaryReportStore(cache);
        var report = TestData.CreateResult("FAKE-example");
        store.Save(report);
        var workflow = new AnalysisWorkflowService(new TestReportRepository(db, new TimeZoneService()), new TestSettingsService(), NullLogger<AnalysisWorkflowService>.Instance, store);
        var result = await workflow.BuildGeneratedModelAsync([report.Id]);
        Assert.False(result.MissingReports);
        Assert.NotNull(result.Model);
        Assert.Equal(report.Id, Assert.Single(result.Model.Injectors).Data.Id);
        Assert.Empty(db.TestReports);
    }

    [Fact]
    public async Task AnalysisWorkflow_RejectsMissingTemporaryReport() {
        await using var db = TestData.CreateInMemoryContext();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var workflow = new AnalysisWorkflowService(new TestReportRepository(db, new TimeZoneService()), new TestSettingsService(), NullLogger<AnalysisWorkflowService>.Instance, new TemporaryReportStore(cache));
        var result = await workflow.BuildGeneratedModelAsync(["FAKE-missing"]);
        Assert.True(result.MissingReports);
        Assert.Null(result.Model);
    }
}
