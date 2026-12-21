namespace TestFusion.Core.Models.ViewModels;

public enum AnalysisComparisonCellKind {
    Normal,
    Header,
    TestHeader,
    Skipped
}

public sealed record AnalysisComparisonCell(string Text = "", string? Heading = null, int ColumnSpan = 1,
    AnalysisComparisonCellKind Kind = AnalysisComparisonCellKind.Normal, int? ResultColor = null,
    string? Description = null, string? TargetId = null, bool StartsCustomerGroup = false);

public sealed record AnalysisComparisonRow(IReadOnlyList<AnalysisComparisonCell> Cells);

public sealed record AnalysisComparisonDetail(string Message, string TargetId);

public sealed record AnalysisComparisonValidation(bool IsValid, string Title, string Message, IReadOnlyList<string> Errors, IReadOnlyList<AnalysisComparisonDetail> Details);

public sealed record AnalysisComparisonTable(int InjectorCount, IReadOnlyList<AnalysisComparisonRow> Rows, AnalysisComparisonValidation? Validation);
