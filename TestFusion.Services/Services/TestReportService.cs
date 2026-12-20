using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Services.Services;

public class TestReportService(ITestReportRepository repository) {
    public async Task<ReportListResult> GetReportListAsync(TestReportFilter filter, int? requestedLimit = null, int? savedLimit = null) {
        var totalCount = await repository.CountAsync();
        var settings = await repository.GetSettingsSnapshotAsync();
        var allowedLimits = ResultLimitOptionBuilder.Create(totalCount, ResultLimitSettings.FromJson(settings?.ResultLimitSettingsJson));
        bool IsAllowed(int? value) => value.HasValue && (value.Value == 0 || allowedLimits.Contains(value.Value));
        var accepted = IsAllowed(requestedLimit);
        var limit = accepted ? requestedLimit!.Value : IsAllowed(savedLimit) ? savedLimit!.Value : allowedLimits.Contains(50) ? 50 : allowedLimits.FirstOrDefault();
        var reports = await repository.GetReportsAsync(filter, limit);
        return new ReportListResult(reports, totalCount, allowedLimits.ToList(), limit, accepted, filter.HasActiveFilters, TestSelectionWindow.Normalize(settings?.SamePartNumberGroupGapMinutes ?? TestSelectionWindow.DefaultMinutes)) { InjectorOverview = InjectorOverviewSettings.FromJson(settings?.InjectorOverviewSettingsJson) };
    }
    public Task<int> DeleteAsync(IReadOnlyCollection<string> ids) => ids.Count == 0 ? Task.FromResult(0) : repository.DeleteAsync(ids);
    public Task<int> DeleteAllAsync() => repository.DeleteAllAsync();
}
