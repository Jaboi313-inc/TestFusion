namespace TestFusion.Core.Models;

public enum TestSelectionTimeUnit {
    Minutes,
    Hours,
    Days,
    Weeks
}

public static class TestSelectionWindow {
    public const int DefaultMinutes = 7 * 24 * 60;
    public const int MaxMinutes = 365 * 24 * 60;

    public static long ToMinutes(int value, TestSelectionTimeUnit unit) {
        var multiplier = unit switch {
            TestSelectionTimeUnit.Minutes => 1L,
            TestSelectionTimeUnit.Hours => 60L,
            TestSelectionTimeUnit.Days => 1440L,
            TestSelectionTimeUnit.Weeks => 10080L,
            _ => 0L
        };
        return (long)value * multiplier;
    }

    public static bool IsValid(int value, TestSelectionTimeUnit unit) {
        var minutes = ToMinutes(value, unit);
        return minutes >= 1 && minutes <= MaxMinutes;
    }

    public static int Normalize(int minutes) {
        return minutes is >= 1 and <= MaxMinutes ? minutes : DefaultMinutes;
    }

    public static (int Value, TestSelectionTimeUnit Unit) ToDisplay(int minutes) {
        minutes = Normalize(minutes);
        if (minutes == DefaultMinutes) { return (7, TestSelectionTimeUnit.Days); }
        if (minutes % 10080 == 0) { return (minutes / 10080, TestSelectionTimeUnit.Weeks); }
        if (minutes % 1440 == 0) { return (minutes / 1440, TestSelectionTimeUnit.Days); }
        if (minutes % 60 == 0) { return (minutes / 60, TestSelectionTimeUnit.Hours); }
        return (minutes, TestSelectionTimeUnit.Minutes);
    }

    public static Dictionary<string, int> BuildTimeGroups(IEnumerable<TestReportModel> reports, int gapMinutes) {
        var groups = new Dictionary<string, int>();
        foreach (var partNumberGroup in reports.GroupBy(x => x.PartNumber)) {
            var ordered = partNumberGroup.OrderBy(x => x.TimeOffTesting).ToList();
            var groupNumber = 0;
            for (var i = 0; i < ordered.Count; i++) {
                if (i > 0 && ordered[i].TimeOffTesting - ordered[i - 1].TimeOffTesting > TimeSpan.FromMinutes(gapMinutes)) {
                    groupNumber++;
                }
                groups[ordered[i].Id] = groupNumber;
            }
        }
        return groups;
    }
}
