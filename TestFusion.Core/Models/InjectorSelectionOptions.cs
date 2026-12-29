namespace TestFusion.Core.Models;

public sealed record InjectorSelectionOptions(IReadOnlyList<TestReportModel> Selected, IReadOnlyList<TestReportModel> SamePartNumber, IReadOnlyList<TestReportModel> SameTimeGroup, bool CanCompare, bool CanSelectAll, bool CanSelectTimeGroup);
