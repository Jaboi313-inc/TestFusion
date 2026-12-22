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

    public static readonly BindableProperty ResetSortCommandProperty = BindableProperty.Create(nameof(ResetSortCommand), typeof(ICommand), typeof(InjectorTableView));
    public static readonly BindableProperty ResetSortTextProperty = BindableProperty.Create(nameof(ResetSortText), typeof(string), typeof(InjectorTableView), string.Empty);
    public static readonly BindableProperty CanResetSortProperty = BindableProperty.Create(nameof(CanResetSort), typeof(bool), typeof(InjectorTableView), false);
    private const int SelectionColumnWidth = 210;

    public static readonly BindableProperty EmptyTextProperty = BindableProperty.Create(nameof(EmptyText),
        typeof(string), typeof(InjectorTableView), string.Empty);

    public Task LoadNavigationAsync() => NavigationArrows.AttachAsync(ReportList, "Home/Index");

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

    public ICommand? ResetSortCommand {
        get => (ICommand?)GetValue(ResetSortCommandProperty);
        set => SetValue(ResetSortCommandProperty, value);
    }

    public string ResetSortText {
        get => (string)GetValue(ResetSortTextProperty);
        set => SetValue(ResetSortTextProperty, value);
    }

    public bool CanResetSort {
        get => (bool)GetValue(CanResetSortProperty);
        set => SetValue(CanResetSortProperty, value);
    }

    public string EmptyText {
        get => (string)GetValue(EmptyTextProperty);
        set => SetValue(EmptyTextProperty, value);
    }

    private void BuildColumns() {
        var columns = Columns.ToArray();
        HeaderRow.Children.Clear();
        HeaderRow.ColumnDefinitions.Clear();
        HeaderRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SelectionColumnWidth) });

        var reset = new Button { Margin = new Thickness(8, 4), HorizontalOptions = LayoutOptions.Start };
        reset.SetBinding(Button.TextProperty, new Binding(nameof(ResetSortText), source: this));
        reset.SetBinding(Button.CommandProperty, new Binding(nameof(ResetSortCommand), source: this));
        reset.SetBinding(Button.IsEnabledProperty, new Binding(nameof(CanResetSort), source: this));
        HeaderRow.Children.Add(reset);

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
            Grid.SetColumn(button, index + 1);
            HeaderRow.Children.Add(button);
        }

        ReportList.ItemTemplate = new DataTemplate(() => CreateRow(columns));
    }

    private static Grid CreateRow(IReadOnlyList<InjectorTableColumn> columns) {
        var row = new Grid {
            MinimumHeightRequest = 44,
            RowDefinitions = { new RowDefinition { Height = GridLength.Auto }, new RowDefinition { Height = new GridLength(1) } }
        };

        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SelectionColumnWidth) });

        var selection = new VerticalStackLayout { Spacing = 4, Padding = new Thickness(8, 4) };
        var checkBox = new CheckBox { HorizontalOptions = LayoutOptions.Start };
        checkBox.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(InjectorTableRow.IsSelected), mode: BindingMode.TwoWay));
        checkBox.SetBinding(CheckBox.IsEnabledProperty, nameof(InjectorTableRow.CanSelect));
        checkBox.SetBinding(SemanticProperties.DescriptionProperty, "Report.PartNumber");
        selection.Children.Add(checkBox);
        selection.Children.Add(CreateSelectionButton(nameof(InjectorTableRow.SelectAllText), nameof(InjectorTableRow.SelectAllCommand), nameof(InjectorTableRow.ShowSelectAll)));
        selection.Children.Add(CreateSelectionButton(nameof(InjectorTableRow.SelectTimeGroupText), nameof(InjectorTableRow.SelectTimeGroupCommand), nameof(InjectorTableRow.ShowSelectTimeGroup)));
        row.Children.Add(selection);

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
            Grid.SetColumn(label, index + 1);
            row.Children.Add(label);
        }

        var separator = new BoxView { Opacity = 0.35 };
        separator.SetAppThemeColor(BoxView.ColorProperty, Colors.LightGray, Colors.Gray);
        Grid.SetRow(separator, 1);
        Grid.SetColumnSpan(separator, columns.Count + 1);
        row.Children.Add(separator);

        return row;
    }

    private static Button CreateSelectionButton(string text, string command, string visibility) {
        var button = new Button { FontSize = 12, Padding = new Thickness(6), LineBreakMode = LineBreakMode.WordWrap, MinimumWidthRequest = 0 };
        button.SetBinding(Button.TextProperty, text);
        button.SetBinding(Button.CommandProperty, command);
        button.SetBinding(Button.IsVisibleProperty, visibility);
        return button;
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
