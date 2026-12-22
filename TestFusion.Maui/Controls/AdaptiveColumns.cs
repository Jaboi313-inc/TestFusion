namespace TestFusion.Maui.Controls;

public sealed class AdaptiveColumns : Grid {
    private readonly double _minimumColumnWidth;
    private readonly int _maximumColumns;
    private readonly View[] _items;
    private int _columns;

    public AdaptiveColumns(double minimumColumnWidth, int maximumColumns, params View[] items) {
        _minimumColumnWidth = minimumColumnWidth;
        _maximumColumns = maximumColumns;
        _items = items;
        ColumnSpacing = 12;
        RowSpacing = 12;
        foreach (var item in items) { Children.Add(item); }
        SizeChanged += (_, _) => UpdateColumns();
        UpdateColumns();
    }

    private void UpdateColumns() {
        var columns = !double.IsFinite(Width) || Width <= 0 ? 1 : Math.Clamp((int)Math.Floor((Width + ColumnSpacing) / (_minimumColumnWidth + ColumnSpacing)), 1, _maximumColumns);
        if (columns == _columns) { return; }
        _columns = columns;
        ColumnDefinitions.Clear();
        RowDefinitions.Clear();
        for (var index = 0; index < columns; index++) { ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star)); }
        for (var index = 0; index < (_items.Length + columns - 1) / columns; index++) { RowDefinitions.Add(new RowDefinition(GridLength.Auto)); }
        for (var index = 0; index < _items.Length; index++) {
            Grid.SetRow((BindableObject)_items[index], index / columns);
            Grid.SetColumn((BindableObject)_items[index], index % columns);
        }
    }
}
