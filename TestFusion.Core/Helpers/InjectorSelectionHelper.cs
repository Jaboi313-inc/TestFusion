using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public static class InjectorSelectionHelper {
    public static bool HaveSamePartNumber(IEnumerable<string> partNumbers) => partNumbers.Distinct(StringComparer.Ordinal).Take(2).Count() <= 1;
    public static bool CanCompare(IEnumerable<TestReportModel> reports) {
        var partNumbers = reports.Select(report => report.PartNumber).ToList();
        return partNumbers.Count > 0 && HaveSamePartNumber(partNumbers);
    }
    public static List<TestReportModel> GetSamePartNumberReports(IEnumerable<TestReportModel> reports, TestReportModel selected) => reports.Where(report => report.PartNumber == selected.PartNumber).ToList();
    public static List<TestReportModel> GetSameTimeGroupReports(IEnumerable<TestReportModel> reports, TestReportModel selected, int gapMinutes) {
        var matching = GetSamePartNumberReports(reports, selected);
        var groups = TestSelectionWindow.BuildTimeGroups(matching, TestSelectionWindow.Normalize(gapMinutes));
        return groups.TryGetValue(selected.Id, out var group) ? matching.Where(report => groups[report.Id] == group).ToList() : [];
    }
}
