using System.Windows.Input;
using TestFusion.Maui.ViewModels;

namespace TestFusion.Maui.Controls;

public partial class InjectorTableView : ContentView {
    public static readonly BindableProperty ColumnsProperty = BindableProperty.Create(nameof(Columns),
        typeof(IReadOnlyList<InjectorTableColumn>), typeof(InjectorTableView),
        propertyChanged: (bindable, _, _) => ((InjectorTableView)bindable).BuildColumns());

    public static readonly BindableProperty RowsProperty = BindableProperty.Create(nameof(Rows),
        typeof(IReadOnlyList<InjectorTableRow>), typeof(InjectorTableView));

    public static readonly BindableProperty SortCommandProperty = BindableProperty.Create(nameof(SortCommand),
        typeof(ICommand), typeof(InjectorTableView));

    public static readonly BindableProperty EmptyTextProperty = BindableProperty.Create(nameof(EmptyText),
        typeof(string), typeof(InjectorTableView), string.Empty);

    public InjectorTableView() {
        InitializeComponent();
    }

    public IReadOnlyList<InjectorTableColumn> Columns {
        get => (IReadOnlyList<InjectorTableColumn>?)GetValue(ColumnsProperty) ?? [];
        set => SetValue(ColumnsProperty, value);
    }

    public IReadOnlyList<InjectorTableRow> Rows {
        get => (IReadOnlyList<InjectorTableRow>?)GetValue(RowsProperty) ?? [];
        set => SetValue(RowsProperty, value);
    }

    public ICommand? SortCommand {
        get => (ICommand?)GetValue(SortCommandProperty);
        set => SetValue(SortCommandProperty, value);
    }

    public string EmptyText {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    private void BuildColumns() {
        var columns = Columns.ToArray();
        HeaderRow.Children.Clear();
        HeaderRow.ColumnDefinitions.Clear();

        for (var index = 0; index < columns.Length; index++) {
            var column = columns[index];
            HeaderRow.ColumnDefinitions.Add(CreateColumnDefinition(column.Key));

            var button = new Button {
                Text = column.Header,
                FontSize = 14,
                FontAttributes = FontAttributes.Bold,
                BackgroundColor = Colors.Transparent,
                BorderWidth = 0,
                Padding = new Thickness(8, 10),
                MinimumWidthRequest = 0,
                HorizontalOptions = LayoutOptions.Start,
                CommandParameter = column.Key
            };

            button.SetBinding(Button.CommandProperty, new Binding(nameof(SortCommand), source: this));
            button.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#202020"), Color.FromArgb("#F5F5F5"));
            ToolTipProperties.SetText(button, column.Header);
            Grid.SetColumn(button, index);
            HeaderRow.Children.Add(button);
        }

        ReportList.ItemTemplate = new DataTemplate(() => CreateRow(columns));
    }

    private static Grid CreateRow(IReadOnlyList<InjectorTableColumn> columns) {
        var row = new Grid {
            MinimumHeightRequest = 44,
            RowDefinitions = { new RowDefinition { Height = GridLength.Star }, new RowDefinition { Height = new GridLength(1) } }
        };

        for (var index = 0; index < columns.Count; index++) {
            row.ColumnDefinitions.Add(CreateColumnDefinition(columns[index].Key));

            var label = new Label {
                Margin = new Thickness(8, 10),
                VerticalTextAlignment = TextAlignment.Center,
                LineBreakMode = LineBreakMode.TailTruncation,
                MaxLines = 1
            };

            label.SetBinding(Label.TextProperty, new Binding($"Cells[{index}]"));
            label.SetBinding(ToolTipProperties.TextProperty, new Binding($"Cells[{index}]"));
            Grid.SetColumn(label, index);
            row.Children.Add(label);
        }

        var separator = new BoxView { Opacity = 0.35 };
        separator.SetAppThemeColor(BoxView.ColorProperty, Colors.LightGray, Colors.Gray);
        Grid.SetRow(separator, 1);
        Grid.SetColumnSpan(separator, Math.Max(1, columns.Count));
        row.Children.Add(separator);

        return row;
    }

    private static ColumnDefinition CreateColumnDefinition(string key) {
        var weight = key switch {
            "datetime" or "customermail" => 1.4,
            "customernotes" or "testnotes" => 1.6,
            "brand" => 0.8,
            _ => 1
        };

        return new ColumnDefinition { Width = new GridLength(weight, GridUnitType.Star) };
    }
}
