namespace TestFusion.Core.Models;

public sealed record TestOverviewStatistics(int Total, int Missing, int NotSeen) {
    public int Present => Total - Missing;
    public int Seen => Total - NotSeen;
    public static TestOverviewStatistics Create(IReadOnlyCollection<DebugUniqueTestRow> tests) => new(tests.Count, tests.Count(x => !x.HasDescription), tests.Count(x => !x.ExistsInDatabase));
    public static List<DebugUniqueTestRow> Filter(IEnumerable<DebugUniqueTestRow> tests, bool missingOnly, bool notSeenOnly) => tests.Where(x => (!missingOnly || !x.HasDescription) && (!notSeenOnly || !x.ExistsInDatabase)).ToList();
}

public sealed record DescriptionResourceStatistics(int Total, int Unlinked, int MissingDutch, int MissingEnglish) {
    public static DescriptionResourceStatistics Create(IReadOnlyCollection<DebugDescriptionResourceRow> resources) => new(resources.Count, resources.Count(x => !x.IsLinked), resources.Count(x => !x.HasDutchDescription), resources.Count(x => !x.HasEnglishDescription));
}

public sealed record LogStatistics(int Total, int Web, int Worker, int Information, int Warning, int Error, int Debug) {
    public static LogStatistics Create(IReadOnlyCollection<DebugLogEntry> logs) => new(logs.Count, logs.Count(x => x.Application.Equals("Web", StringComparison.OrdinalIgnoreCase)), logs.Count(x => x.Application.Equals("Worker", StringComparison.OrdinalIgnoreCase)), logs.Count(x => x.Level.Equals("Information", StringComparison.OrdinalIgnoreCase)), logs.Count(x => x.Level.Equals("Warning", StringComparison.OrdinalIgnoreCase)), logs.Count(x => x.Level.Equals("Error", StringComparison.OrdinalIgnoreCase)), logs.Count(x => x.Level.Equals("Debug", StringComparison.OrdinalIgnoreCase)));
}
