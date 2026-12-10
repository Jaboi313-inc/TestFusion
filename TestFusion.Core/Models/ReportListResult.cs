namespace TestFusion.Core.Models;

public sealed record ReportListResult(List<TestReportModel> Reports, int TotalCount, IReadOnlyList<int> AllowedLimits, int SelectedLimit, bool RequestedLimitAccepted, bool HasActiveFilters, int SamePartNumberGroupGapMinutes);

public sealed record ReportListSettingsSnapshot(string? ResultLimitSettingsJson, int SamePartNumberGroupGapMinutes);
