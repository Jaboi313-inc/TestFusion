namespace TestFusion.Core.Models;

public sealed class TestReportFilter {
    public string? PartNumber { get; init; }
    public string? Brand { get; init; }
    public string? Type { get; init; }
    public string? CustomerName { get; init; }
    public string? CustomerPhone { get; init; }
    public string? CustomerMail { get; init; }
    public string? CustomerNotes { get; init; }
    public string? TestNotes { get; init; }
    public string? InjectorSerialNumber { get; init; }
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }

    public bool HasActiveFilters =>
            !string.IsNullOrWhiteSpace(PartNumber) ||
            !string.IsNullOrWhiteSpace(Brand) ||
            !string.IsNullOrWhiteSpace(Type) ||
            !string.IsNullOrWhiteSpace(CustomerName) ||
            !string.IsNullOrWhiteSpace(CustomerPhone) ||
            !string.IsNullOrWhiteSpace(CustomerMail) ||
            !string.IsNullOrWhiteSpace(CustomerNotes) ||
            !string.IsNullOrWhiteSpace(TestNotes) ||
            !string.IsNullOrWhiteSpace(InjectorSerialNumber) ||
            DateFrom.HasValue ||
            DateTo.HasValue;
}
