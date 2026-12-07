using TestFusion.Core.Models;

namespace TestFusion.Web.Models;

public sealed record DebugUniqueTestRow(string TestName, string? Description, bool ExistsInDatabase = false) {
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
}

public sealed record DebugDescriptionResourceRow(string ResourceKey, IReadOnlyList<string> TestNames, string? DutchDescription, string? EnglishDescription) {
    public bool IsLinked => TestNames.Count > 0;
    public bool HasDutchDescription => !string.IsNullOrWhiteSpace(DutchDescription);
    public bool HasEnglishDescription => !string.IsNullOrWhiteSpace(EnglishDescription);
    public bool HasIssue => !IsLinked || !HasDutchDescription || !HasEnglishDescription;
}

public class DebugViewModel {
    public List<TestReportModel> TestReports { get; set; } = [];
    public List<DebugLogEntry> Logs { get; set; } = [];
    public List<DebugUniqueTestRow> UniqueTests { get; set; } = [];
    public List<DebugDescriptionResourceRow> DescriptionResources { get; set; } = [];
    public bool MissingOnly { get; set; }
    public bool NotSeenOnly { get; set; }

    public string JsonId { get; set; } = string.Empty;

    public string? RawJson { get; set; }
    public string? ProcessedJson { get; set; }
    public string? StoredJson { get; set; }

    public bool StoredJsonFound { get; set; }
    public bool? ProcessedMatchesStored { get; set; }
    public string? JsonError { get; set; }

    public bool ShowDebugInformation { get; set; }

    public Dictionary<string, PageNavigationSettings> NavigationPages { get; set; } = [];
}