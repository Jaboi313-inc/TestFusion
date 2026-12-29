using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Tests.Core;

public class AnalysisComparisonHighlightTests {
    [Fact]
    public void Find_HighlightsEntireTestAndInjectorColumn() {
        var table = CreateTable();

        var highlight = AnalysisComparisonHighlight.Find(table, "second-test-injector-2");

        Assert.NotNull(highlight);
        Assert.Equal(5, highlight.FirstRow);
        Assert.Equal(7, highlight.LastRow);
        Assert.Equal(2, highlight.Column);
        Assert.True(highlight.IncludesRow(6));
        Assert.False(highlight.IncludesRow(4));
        Assert.False(highlight.IncludesRow(8));
        Assert.True(highlight.IncludesColumn(1, 2));
        Assert.True(highlight.IncludesColumn(2, 1));
        Assert.False(highlight.IncludesColumn(1, 1));
        Assert.False(highlight.IncludesColumn(3, 1));
    }

    [Fact]
    public void Find_HighlightsOnlyHeaderBlockForGeneralDifference() {
        var highlight = AnalysisComparisonHighlight.Find(CreateTable(), "general-injector-3");

        Assert.Equal(new AnalysisComparisonHighlight(0, 2, 3), highlight);
    }

    [Fact]
    public void Find_ResolvesLogicalColumnAfterMergedHeader() {
        var highlight = AnalysisComparisonHighlight.Find(CreateTable(), "third-customer");

        Assert.Equal(new AnalysisComparisonHighlight(0, 2, 3), highlight);
    }

    [Fact]
    public void Find_ReturnsNullForMissingTarget() {
        Assert.Null(AnalysisComparisonHighlight.Find(CreateTable(), "missing"));
    }

    private static AnalysisComparisonTable CreateTable() {
        const AnalysisComparisonCellKind header = AnalysisComparisonCellKind.Header;
        const AnalysisComparisonCellKind test = AnalysisComparisonCellKind.TestHeader;
        return new AnalysisComparisonTable(3, [
            new([new(Kind: header), new(Kind: header, ColumnSpan: 2), new(Kind: header, TargetId: "third-customer")]),
            new([new(Kind: header), new(Kind: header), new(Kind: header), new(Kind: header, TargetId: "general-injector-3")]),
            new([new(Kind: header), new(Kind: header), new(Kind: header), new(Kind: header)]),
            new([new(Kind: test), new(Kind: test), new(Kind: test), new(Kind: test)]),
            new([new(), new(), new(), new()]),
            new([new(Kind: test), new(Kind: test), new(Kind: test, TargetId: "second-test-injector-2"), new(Kind: test)]),
            new([new(), new(), new(), new()]),
            new([new(), new(), new(), new()]),
            new([new(Kind: test), new(Kind: test), new(Kind: test), new(Kind: test)])
        ], null);
    }
}
