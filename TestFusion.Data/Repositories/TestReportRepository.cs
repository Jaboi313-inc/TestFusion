using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data.Queries;

namespace TestFusion.Data.Repositories;

public class TestReportRepository(AppDbContext db, ITimeZoneService timeZoneService) : ITestReportRepository {
    public Task<int> CountAsync() => db.TestReports.CountAsync();
    public Task<ReportListSettingsSnapshot?> GetSettingsSnapshotAsync() => db.ApplicationSettings.AsNoTracking().Where(x => x.Id == 1).Select(x => new ReportListSettingsSnapshot(x.ResultLimitSettingsJson, x.SamePartNumberGroupGapMinutes, x.InjectorOverviewSettingsJson)).FirstOrDefaultAsync();

    public Task<List<TestReportModel>> GetReportsAsync(TestReportFilter filter, int limit = 0) {
        IQueryable<TestReportModel> query = db.TestReports.AsNoTracking().ApplyFilters(filter, timeZoneService).OrderByDescending(x => x.TimeOffTesting);
        if (!filter.HasActiveFilters && limit > 0) { query = query.Take(limit); }
        return query.ToListAsync();
    }

    public Task<List<TestReportModel>> GetByIdsAsync(IReadOnlyCollection<string> ids) => db.TestReports.AsNoTracking().Where(x => ids.Contains(x.Id)).ToListAsync();
    public Task<TestReportModel?> GetByIdAsync(string id) => db.TestReports.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
    public Task<List<string>> GetStoredJsonAsync() => db.TestReports.AsNoTracking().Where(x => !x.Id.StartsWith("FAKE-")).Select(x => x.Json).ToListAsync();
    public Task<int> DeleteAsync(IReadOnlyCollection<string> ids) => db.TestReports.Where(x => ids.Contains(x.Id)).ExecuteDeleteAsync();
    public Task<int> DeleteAllAsync() => db.TestReports.ExecuteDeleteAsync();
}
