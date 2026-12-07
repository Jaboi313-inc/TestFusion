namespace TestFusion.Web.Models;

public sealed record DebugTestDescriptionRow(string TestName, string PartBrand, string? Description) {
    public bool HasDescription => !string.IsNullOrWhiteSpace(Description);
}

public sealed class DebugTestDescriptionsViewModel {
    public List<DebugTestDescriptionRow> Tests { get; init; } = new();
    public bool MissingOnly { get; init; }
}
