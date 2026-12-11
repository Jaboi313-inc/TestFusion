namespace TestFusion.Core.Models;

public sealed record DebugUniqueTestRow(string TestName, string? Description, bool ExistsInDatabase = false) {
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
}

public sealed record DebugDescriptionResourceRow(string ResourceKey, IReadOnlyList<string> TestNames, string? DutchDescription, string? EnglishDescription) {
    public bool IsLinked => TestNames.Count > 0;
    public bool HasDutchDescription => !string.IsNullOrWhiteSpace(DutchDescription);
    public bool HasEnglishDescription => !string.IsNullOrWhiteSpace(EnglishDescription);
    public bool HasIssue => !IsLinked || !HasDutchDescription || !HasEnglishDescription;
}

public sealed record TestDescriptionExportRow(
    [property: System.Text.Json.Serialization.JsonPropertyName("testName")] string TestName,
    [property: System.Text.Json.Serialization.JsonPropertyName("description")] string? Description);
