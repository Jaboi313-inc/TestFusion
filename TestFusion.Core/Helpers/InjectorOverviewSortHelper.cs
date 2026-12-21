using System.Globalization;
using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public static class InjectorOverviewSortHelper {
    public static List<TestReportModel> Sort(IEnumerable<TestReportModel> reports, InjectorOverviewColumn? column, bool descending = false) {
        if (column == null) {
            return reports.ToList();
        }

        if (column.Key == "datetime") {
            return (descending
                ? reports.OrderByDescending(report => report.TimeOffTesting)
                : reports.OrderBy(report => report.TimeOffTesting)).ToList();
        }

        IComparer<string> comparer = column.Key == "partnumber"
            ? PartNumberComparer.Instance
            : StringComparer.Create(CultureInfo.CurrentCulture, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.NumericOrdering);

        string Value(TestReportModel report) => column.GetDisplayValue(report, _ => string.Empty);

        return (descending
            ? reports.OrderByDescending(Value, comparer)
            : reports.OrderBy(Value, comparer)).ToList();
    }
}
