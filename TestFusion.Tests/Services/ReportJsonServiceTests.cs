using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Enums;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Data.Repositories;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class ReportJsonServiceTests {
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LoadJsonViewer_ReportsActualStages(bool hasStoredReport) {
        await using var db = TestData.CreateInMemoryContext();
        var jsonService = new JSONService(new TimeZoneService());
        var playwright = new FakePlaywright();
        var rawJson = TestData.CreateSourceJson("report-1");
        playwright.JsonById["report-1"] = rawJson;
        var model = new DebugViewModel { JsonId = "report-1" };
        if (hasStoredReport) { model.TestReports.Add(jsonService.ConvertToTestReportModel(jsonService.ConvertToTestResultModel(rawJson))); }
        var progress = new StageRecorder();
        var service = new ReportJsonService(playwright, jsonService, new TestReportRepository(db, new TimeZoneService()), NullLogger<ReportJsonService>.Instance);

        await service.LoadJsonViewerAsync(model, progress);

        var expected = new List<ReportJsonLoadStage> { ReportJsonLoadStage.ReadStored, ReportJsonLoadStage.FetchRaw, ReportJsonLoadStage.Process };
        if (hasStoredReport) { expected.Add(ReportJsonLoadStage.CompareStored); }
        Assert.Equal(expected, progress.Stages);
        Assert.NotNull(model.RawJson);
        Assert.NotNull(model.ProcessedJson);
        Assert.Null(model.JsonError);
        Assert.Equal(hasStoredReport, model.StoredJsonFound);
        if (hasStoredReport) { Assert.True(model.ProcessedMatchesStored); }
        else { Assert.Null(model.ProcessedMatchesStored); }
    }

    [Fact]
    public async Task LoadJsonViewer_WhenSourceFails_DoesNotReportLaterStages() {
        await using var db = TestData.CreateInMemoryContext();
        var playwright = new FakePlaywright { GetDataException = new InvalidOperationException("Source unavailable") };
        var service = new ReportJsonService(playwright, new JSONService(new TimeZoneService()), new TestReportRepository(db, new TimeZoneService()), NullLogger<ReportJsonService>.Instance);
        var model = new DebugViewModel { JsonId = "report-1" };
        var progress = new StageRecorder();

        await service.LoadJsonViewerAsync(model, progress);

        Assert.Equal(new[] { ReportJsonLoadStage.ReadStored, ReportJsonLoadStage.FetchRaw }, progress.Stages);
        Assert.Equal("Source unavailable", model.JsonError);
    }

    [Fact]
    public async Task LoadJsonViewer_FakeReport_DoesNotFetchFromSource() {
        await using var db = TestData.CreateInMemoryContext();
        var playwright = new FakePlaywright();
        var service = new ReportJsonService(playwright, new JSONService(new TimeZoneService()), new TestReportRepository(db, new TimeZoneService()), NullLogger<ReportJsonService>.Instance);
        var model = new DebugViewModel { JsonId = "FAKE-example", TestReports = [TestData.CreateReport("FAKE-example")] };
        var progress = new StageRecorder();

        await service.LoadJsonViewerAsync(model, progress);

        Assert.Equal(new[] { ReportJsonLoadStage.ReadStored }, progress.Stages);
        Assert.Empty(playwright.RequestedIds);
        Assert.NotNull(model.StoredJson);
    }

    private sealed class StageRecorder : IProgress<ReportJsonLoadStage> {
        public List<ReportJsonLoadStage> Stages { get; } = [];

        public void Report(ReportJsonLoadStage value) => Stages.Add(value);
    }
}
