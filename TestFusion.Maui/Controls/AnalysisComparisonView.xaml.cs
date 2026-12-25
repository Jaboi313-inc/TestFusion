using TestFusion.Core.Helpers;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Maui.Platforms.Windows;

namespace TestFusion.Maui.Controls;

public partial class AnalysisComparisonView : ContentView {
    public static readonly BindableProperty TableProperty = BindableProperty.Create(nameof(Table), typeof(AnalysisComparisonTable), typeof(AnalysisComparisonView),
        propertyChanged: (bindable, _, _) => ((AnalysisComparisonView)bindable).BuildTable());
    public static readonly BindableProperty DetailsTextProperty = BindableProperty.Create(nameof(DetailsText), typeof(string), typeof(AnalysisComparisonView), string.Empty);
    public static readonly BindableProperty ExactDifferencesTextProperty = BindableProperty.Create(nameof(ExactDifferencesText), typeof(string), typeof(AnalysisComparisonView), string.Empty);
    public static readonly BindableProperty ShowDifferenceTextProperty = BindableProperty.Create(nameof(ShowDifferenceText), typeof(string), typeof(AnalysisComparisonView), string.Empty);
    public static readonly BindableProperty DescriptionInfoTextProperty = BindableProperty.Create(nameof(DescriptionInfoText), typeof(string), typeof(AnalysisComparisonView), string.Empty);

    private const double TestInfoColumnWidth = 260;
    private readonly Dictionary<string, View> _targets = new(StringComparer.Ordinal);
    private readonly List<View> _stickyHeaders = [];
    private readonly List<View> _stickyTestInformation = [];
    private readonly StickyScrollComposition _stickyScroll = new();

    public Task LoadNavigationAsync() => NavigationArrows.AttachAsync(TableScroll, "Analysis/Index");

    public AnalysisComparisonView() {
        InitializeComponent();
    }

    public AnalysisComparisonTable? Table {
        get => (AnalysisComparisonTable?)GetValue(TableProperty);
        set => SetValue(TableProperty, value);
    }

    public string DetailsText {
        get => (string)GetValue(DetailsTextProperty);
        set => SetValue(DetailsTextProperty, value);
    }

    public string ExactDifferencesText {
        get => (string)GetValue(ExactDifferencesTextProperty);
        set => SetValue(ExactDifferencesTextProperty, value);
    }

    public string ShowDifferenceText {
        get => (string)GetValue(ShowDifferenceTextProperty);
        set => SetValue(ShowDifferenceTextProperty, value);
    }

    public string DescriptionInfoText {
        get => (string)GetValue(DescriptionInfoTextProperty);
        set => SetValue(DescriptionInfoTextProperty, value);
    }

    public Task ScrollToTargetAsync(string targetId) {
        if (!_targets.TryGetValue(targetId, out var target)) { return Task.CompletedTask; }

        var headerHeight = _stickyHeaders.Select(cell => cell.Y + Math.Max(0, cell.Height)).DefaultIfEmpty(0).Max();
        var x = Math.Max(0, target.X - TestInfoColumnWidth);
        var y = _stickyHeaders.Contains(target) ? TableScroll.ScrollY : Math.Max(0, target.Y - headerHeight);
        return TableScroll.ScrollToAsync(x, y, false);
    }

    private void BuildTable() {
        _stickyScroll.Clear();
        Matrix.Children.Clear();
        Matrix.RowDefinitions.Clear();
        Matrix.ColumnDefinitions.Clear();
        _targets.Clear();
        _stickyHeaders.Clear();
        _stickyTestInformation.Clear();
        ValidationContent.Children.Clear();
        ValidationPanel.IsVisible = false;

        if (Table == null) { return; }

        Matrix.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(TestInfoColumnWidth) });
        for (var index = 0; index < Table.InjectorCount; index++) {
            Matrix.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        }

        var headerRowCount = Table.Rows.TakeWhile(row => row.Cells.Count > 0 && row.Cells.All(cell => cell.Kind == AnalysisComparisonCellKind.Header)).Count();
        for (var rowIndex = 0; rowIndex < Table.Rows.Count; rowIndex++) {
            Matrix.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var columnIndex = 0;
            foreach (var cell in Table.Rows[rowIndex].Cells) {
                var view = CreateCell(cell);
                Grid.SetRow((BindableObject)view, rowIndex);
                Grid.SetColumn((BindableObject)view, columnIndex);
                Grid.SetColumnSpan((BindableObject)view, cell.ColumnSpan);

                var stickyHeader = rowIndex < headerRowCount;
                var stickyTestInformation = columnIndex == 0;
                if (stickyHeader) { _stickyHeaders.Add(view); }
                if (stickyTestInformation) { _stickyTestInformation.Add(view); }
                view.ZIndex = stickyHeader ? (stickyTestInformation ? 5 : 4) : (stickyTestInformation ? 2 : 0);
                Matrix.Children.Add(view);
                columnIndex += cell.ColumnSpan;

                if (cell.TargetId != null) { _targets[cell.TargetId] = view; }
            }
        }

        AddStickyBackgrounds(headerRowCount, Table.Rows.Count, Matrix.ColumnDefinitions.Count);
        _stickyScroll.Attach(TableScroll, _stickyHeaders, _stickyTestInformation);
        if (Table.Validation != null) { BuildValidation(Table.Validation); }
    }

    private void AddStickyBackgrounds(int headerRowCount, int rowCount, int columnCount) {
        if (rowCount == 0) { return; }

        var columnBackground = CreateStickyBackground("#FFFFFF", "#1D1D1D", 1, rowCount, 1);
        _stickyTestInformation.Insert(0, columnBackground);

        var columnDivider = CreateStickyBackground("#B8B8B8", "#626262", 6, rowCount, 1);
        columnDivider.WidthRequest = 2;
        columnDivider.HorizontalOptions = LayoutOptions.End;
        _stickyTestInformation.Add(columnDivider);

        if (headerRowCount == 0) { return; }

        var headerBackground = CreateStickyBackground("#F2F2F2", "#2B2B2B", 3, headerRowCount, columnCount);
        _stickyHeaders.Insert(0, headerBackground);

        var headerDivider = CreateStickyBackground("#B8B8B8", "#626262", 6, headerRowCount, columnCount);
        headerDivider.HeightRequest = 2;
        headerDivider.VerticalOptions = LayoutOptions.End;
        _stickyHeaders.Add(headerDivider);
    }

    private BoxView CreateStickyBackground(string light, string dark, int zIndex, int rowSpan, int columnSpan) {
        var background = new BoxView { InputTransparent = true, ZIndex = zIndex };
        background.SetAppThemeColor(BoxView.ColorProperty, Color.FromArgb(light), Color.FromArgb(dark));
        Grid.SetRowSpan((BindableObject)background, rowSpan);
        Grid.SetColumnSpan((BindableObject)background, columnSpan);
        Matrix.Children.Add(background);
        return background;
    }

    private View CreateCell(AnalysisComparisonCell cell) {
        var content = new VerticalStackLayout { Spacing = 5, Padding = 9 };
        var border = new Border { StrokeThickness = 0.5, Padding = 0, Content = content };
        border.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Colors.LightGray), new SolidColorBrush(Color.FromArgb("#555555")));

        Color? textColor = null;
        if (cell.ResultColor is int resultColor) {
            border.BackgroundColor = Color.FromArgb(AnalysisHelper.GetResultBackgroundColor(resultColor));
            textColor = Color.FromArgb(AnalysisHelper.GetResultTextColor(resultColor));
        } else {
            var (light, dark) = cell.Kind switch {
                AnalysisComparisonCellKind.Header => ("#F2F2F2", "#2B2B2B"),
                AnalysisComparisonCellKind.TestHeader => ("#E7ECE8", "#303A34"),
                AnalysisComparisonCellKind.Skipped => ("#E5E5E5", "#3B3B3B"),
                _ => ("#FFFFFF", "#1D1D1D")
            };
            border.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb(light), Color.FromArgb(dark));
        }

        if (!string.IsNullOrEmpty(cell.Heading)) {
            var heading = CreateLabel(cell.Heading, true, textColor);
            if (cell.Description != null) {
                var description = CreateLabel(cell.Description, false, textColor);
                description.IsVisible = false;
                var info = new Button { Text = "ⓘ", Padding = 0, MinimumWidthRequest = 28, WidthRequest = 28, HeightRequest = 28, FontSize = 17, BackgroundColor = Colors.Transparent };
                info.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#087C3D"), Color.FromArgb("#7BE2A4"));
                info.SetBinding(SemanticProperties.DescriptionProperty, new Binding(nameof(DescriptionInfoText), source: this));
                ToolTipProperties.SetText(info, cell.Description);
                info.Clicked += (_, _) => description.IsVisible = !description.IsVisible;
                var title = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto } } };
                title.Children.Add(heading);
                Grid.SetColumn(info, 1);
                title.Children.Add(info);
                content.Children.Add(title);
                if (!string.IsNullOrEmpty(cell.Text)) { content.Children.Add(CreateLabel(cell.Text, false, textColor)); }
                content.Children.Add(description);
            } else {
                content.Children.Add(heading);
                if (!string.IsNullOrEmpty(cell.Text)) { content.Children.Add(CreateLabel(cell.Text, false, textColor)); }
            }
        } else if (!string.IsNullOrEmpty(cell.Text)) {
            content.Children.Add(CreateLabel(cell.Text, false, textColor));
        }

        if (!cell.StartsCustomerGroup) { return border; }

        var segment = new Grid { ColumnDefinitions = { new ColumnDefinition { Width = new GridLength(2) }, new ColumnDefinition { Width = GridLength.Star } } };
        var line = new BoxView();
        line.SetAppThemeColor(BoxView.ColorProperty, Color.FromArgb("#858585"), Color.FromArgb("#828282"));
        segment.Children.Add(line);
        Grid.SetColumn(border, 1);
        segment.Children.Add(border);
        return segment;
    }

    private void BuildValidation(AnalysisComparisonValidation validation) {
        ValidationPanel.IsVisible = true;
        var light = Color.FromArgb(validation.IsValid ? "#EDF8EF" : "#FFF1EF");
        var dark = Color.FromArgb(validation.IsValid ? "#183C2A" : "#452925");
        ValidationPanel.SetAppThemeColor(VisualElement.BackgroundColorProperty, light, dark);
        ValidationPanel.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Color.FromArgb(validation.IsValid ? "#70B987" : "#D99184")), new SolidColorBrush(Color.FromArgb(validation.IsValid ? "#3C9460" : "#CB7061")));
        ValidationContent.Children.Add(CreateLabel(validation.Title, true));
        ValidationContent.Children.Add(CreateLabel(validation.Message));

        if (validation.Errors.Count == 0) { return; }

        var details = new VerticalStackLayout { IsVisible = false, Spacing = 6 };
        foreach (var error in validation.Errors) { details.Children.Add(CreateLabel(error)); }

        if (validation.Details.Count > 0) {
            var exact = CreateLabel(string.Empty, true);
            exact.SetBinding(Label.TextProperty, new Binding(nameof(ExactDifferencesText), source: this));
            details.Children.Add(exact);

            foreach (var difference in validation.Details) {
                var line = new Grid { ColumnSpacing = 8, ColumnDefinitions = { new ColumnDefinition { Width = GridLength.Star }, new ColumnDefinition { Width = GridLength.Auto } } };
                line.Children.Add(CreateLabel(difference.Message));
                if (_targets.ContainsKey(difference.TargetId)) {
                    var show = new Button { Padding = new Thickness(10, 4), VerticalOptions = LayoutOptions.Center };
                    show.SetBinding(Button.TextProperty, new Binding(nameof(ShowDifferenceText), source: this));
                    show.Clicked += async (_, _) => await ScrollToTargetAsync(difference.TargetId);
                    Grid.SetColumn(show, 1);
                    line.Children.Add(show);
                }
                details.Children.Add(line);
            }
        }

        var toggle = new Button { HorizontalOptions = LayoutOptions.Start };
        toggle.SetBinding(Button.TextProperty, new Binding(nameof(DetailsText), source: this));
        toggle.Clicked += (_, _) => details.IsVisible = !details.IsVisible;
        ValidationContent.Children.Add(toggle);
        ValidationContent.Children.Add(details);
    }

    private static Label CreateLabel(string text, bool bold = false, Color? color = null) {
        var label = new Label { Text = text, FontSize = 14, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None, LineBreakMode = LineBreakMode.WordWrap };
        if (color != null) { label.TextColor = color; }
        else { label.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#202020"), Color.FromArgb("#F5F5F5")); }
        return label;
    }
}
