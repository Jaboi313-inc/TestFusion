using TestFusion.Core.Models;

namespace TestFusion.Core.Interfaces;

public interface ITestReportRepository {
    Task<int> CountAsync();
    Task<ReportListSettingsSnapshot?> GetSettingsSnapshotAsync();
    Task<List<TestReportModel>> GetReportsAsync(TestReportFilter filter, int limit = 0);
    Task<List<TestReportModel>> GetByIdsAsync(IReadOnlyCollection<string> ids);
    Task<TestReportModel?> GetByIdAsync(string id);
    Task<List<string>> GetStoredJsonAsync();
    Task<int> DeleteAsync(IReadOnlyCollection<string> ids);
    Task<int> DeleteAllAsync();
}
