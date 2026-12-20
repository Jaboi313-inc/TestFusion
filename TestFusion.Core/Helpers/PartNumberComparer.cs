using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public sealed class PartNumberComparer : IComparer<string> {
    public static PartNumberComparer Instance { get; } = new();
    public int Compare(string? x, string? y) {
        var a = (x ?? string.Empty).Trim().ToUpperInvariant();
        var b = (y ?? string.Empty).Trim().ToUpperInvariant();
        for (var i = 0; i < Math.Min(a.Length, b.Length); i++) {
            var group = GetCharacterGroup(a[i]).CompareTo(GetCharacterGroup(b[i]));
            if (group != 0) { return group; }
            var comparison = a[i].CompareTo(b[i]);
            if (comparison != 0) { return comparison; }
        }
        return a.Length.CompareTo(b.Length);
    }
    private static int GetCharacterGroup(char value) => value is >= '0' and <= '9' ? 0 : value is >= 'A' and <= 'Z' ? 1 : 2;

    public static Dictionary<string, int> BuildSortRanks(IEnumerable<TestReportModel> reports) {
        var ordered = reports.Select(report => report.PartNumber ?? string.Empty).Distinct(StringComparer.Ordinal).OrderBy(value => value, Instance).ToList();
        var ranks = new Dictionary<string, int>(StringComparer.Ordinal);
        var rank = 0;
        for (var i = 0; i < ordered.Count; i++) {
            if (i > 0 && Instance.Compare(ordered[i - 1], ordered[i]) != 0) { rank++; }
            ranks[ordered[i]] = rank;
        }
        return ranks;
    }
}
