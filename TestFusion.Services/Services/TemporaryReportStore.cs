using Microsoft.Extensions.Caching.Memory;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.TestResult;

namespace TestFusion.Services.Services;

public class TemporaryReportStore(IMemoryCache cache) : ITemporaryReportStore {
    public void Save(TestResultModel report) {
        if (!SimulatedReportService.IsFakeReportId(report.Id)) { throw new ArgumentException("Only simulated reports may be stored temporarily.", nameof(report)); }
        cache.Set(report.Id, report, TimeSpan.FromHours(1));
    }

    public TestResultModel? Find(string id) => cache.TryGetValue<TestResultModel>(id, out var report) ? report : null;
}
