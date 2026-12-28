namespace TestFusion.Core.Models.ViewModels;

public sealed record AnalysisComparisonHighlight(int FirstRow, int LastRow, int Column) {
    public bool IncludesRow(int row) => row >= FirstRow && row <= LastRow;
    public bool IncludesColumn(int column, int span) => Column >= column && Column < column + span;

    public static AnalysisComparisonHighlight? Find(AnalysisComparisonTable table, string targetId) {
        for (var row = 0; row < table.Rows.Count; row++) {
            var column = 0;
            foreach (var cell in table.Rows[row].Cells) {
                if (cell.TargetId == targetId) { return Create(table, row, column); }
                column += cell.ColumnSpan;
            }
        }
        return null;
    }

    private static AnalysisComparisonHighlight Create(AnalysisComparisonTable table, int row, int column) {
        AnalysisComparisonCellKind Kind(int index) => table.Rows[index].Cells[0].Kind;

        var first = row;
        var last = row;
        if (Kind(row) == AnalysisComparisonCellKind.Header) {
            while (first > 0 && Kind(first - 1) == AnalysisComparisonCellKind.Header) { first--; }
            while (last + 1 < table.Rows.Count && Kind(last + 1) == AnalysisComparisonCellKind.Header) { last++; }
        } else {
            while (first > 0 && Kind(first) != AnalysisComparisonCellKind.TestHeader && Kind(first - 1) != AnalysisComparisonCellKind.Header) { first--; }
            while (last + 1 < table.Rows.Count && Kind(last + 1) is not (AnalysisComparisonCellKind.Header or AnalysisComparisonCellKind.TestHeader)) { last++; }
        }
        return new AnalysisComparisonHighlight(first, last, column);
    }
}
