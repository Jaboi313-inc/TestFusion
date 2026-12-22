namespace TestFusion.Maui.Controls;

public sealed class AdaptiveColumns : Grid {
    private readonly double _minimumColumnWidth;
    private readonly int _maximumColumns;
    private readonly double? _maximumColumnWidth;
    private readonly View[] _items;
    private int _columns;
    private GridLength _columnWidth = GridLength.Star;

    public AdaptiveColumns(double minimumColumnWidth, int maximumColumns, params View[] items)
        : this(minimumColumnWidth, maximumColumns, null, items) { }

    public AdaptiveColumns(double minimumColumnWidth, int maximumColumns, double? maximumColumnWidth, params View[] items) {
        _minimumColumnWidth = minimumColumnWidth;
        _maximumColumns = maximumColumns;
        _maximumColumnWidth = maximumColumnWidth;
        _items = items;
        ColumnSpacing = 12;
        RowSpacing = 12;
        foreach (var item in items) { Children.Add(item); }
        SizeChanged += (_, _) => UpdateColumns();
        UpdateColumns();
    }

    private void UpdateColumns() {
        var hasWidth = double.IsFinite(Width) && Width > 0;
        var columns = hasWidth ? Math.Clamp((int)Math.Floor((Width + ColumnSpacing) / (_minimumColumnWidth + ColumnSpacing)), 1, _maximumColumns) : 1;
        var columnWidth = hasWidth && _maximumColumnWidth is double maximum
            ? new GridLength(Math.Min(maximum, (Width - (columns - 1) * ColumnSpacing) / columns))
            : GridLength.Star;
        if (columns == _columns && columnWidth.Equals(_columnWidth)) { return; }
        _columns = columns;
        _columnWidth = columnWidth;
        ColumnDefinitions.Clear();
        RowDefinitions.Clear();
        for (var index = 0; index < columns; index++) { ColumnDefinitions.Add(new ColumnDefinition(columnWidth)); }
        for (var index = 0; index < (_items.Length + columns - 1) / columns; index++) { RowDefinitions.Add(new RowDefinition(GridLength.Auto)); }
        for (var index = 0; index < _items.Length; index++) {
            Grid.SetRow((BindableObject)_items[index], index / columns);
            Grid.SetColumn((BindableObject)_items[index], index % columns);
        }
    }
}
