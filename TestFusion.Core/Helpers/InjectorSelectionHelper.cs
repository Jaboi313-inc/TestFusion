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

    public static InjectorSelectionOptions GetOptions(IEnumerable<TestReportModel> orderedReports, IReadOnlySet<string> selectedIds, int gapMinutes) {
        var reports = orderedReports.ToList();
        var selected = reports.Where(report => selectedIds.Contains(report.Id)).ToList();
        if (!CanCompare(selected)) {
            return new InjectorSelectionOptions(selected, [], [], false, false, false);
        }

        var samePart = GetSamePartNumberReports(reports, selected[0]);
        var sameTime = GetSameTimeGroupReports(samePart, selected[0], gapMinutes);
        var timeIds = sameTime.Select(report => report.Id).ToHashSet(StringComparer.Ordinal);

        return new InjectorSelectionOptions(selected, samePart, sameTime, true,
            samePart.Any(report => !selectedIds.Contains(report.Id)),
            sameTime.Count < samePart.Count && selected.All(report => timeIds.Contains(report.Id)) && sameTime.Any(report => !selectedIds.Contains(report.Id)));
    }
}
