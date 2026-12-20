namespace TestFusion.Core.Models.ViewModels;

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

    public DiagnosticsSettings Diagnostics { get; set; } = new();
    public bool ShowDebugInformation { get; set; }

    public Dictionary<string, PageNavigationSettings> NavigationPages { get; set; } = [];
}