using TestFusion.Core.Helpers;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Platforms.Windows;

namespace TestFusion.Maui.Controls;

public sealed class PdfTestSelectionListView : ContentView {
    public static readonly BindableProperty RowsProperty = BindableProperty.Create(nameof(Rows), typeof(IReadOnlyList<PdfTestSelectionRow>), typeof(PdfTestSelectionListView),
        propertyChanged: (bindable, _, _) => ((PdfTestSelectionListView)bindable).BuildList());
    public static readonly BindableProperty UseStatusIconsProperty = BindableProperty.Create(nameof(UseStatusIcons), typeof(bool), typeof(PdfTestSelectionListView), false,
        propertyChanged: (bindable, _, _) => ((PdfTestSelectionListView)bindable).BuildList());

    private const int IndicatorWidth = 20;
    private const int InjectorGap = 4;
    private const int CustomerGap = 12;
    private const int NameWidth = 180;
    private readonly VerticalStackLayout _list = new() { Spacing = 6 };

    public event Action<string>? TargetRequested;

    public PdfTestSelectionListView() {
        Content = new ScrollView { Orientation = ScrollOrientation.Both, Content = _list };
    }

    public IReadOnlyList<PdfTestSelectionRow> Rows {
        get => (IReadOnlyList<PdfTestSelectionRow>?)GetValue(RowsProperty) ?? [];
        set => SetValue(RowsProperty, value);
    }

    public bool UseStatusIcons {
        get => (bool)GetValue(UseStatusIconsProperty);
        set => SetValue(UseStatusIconsProperty, value);
    }

    private void BuildList() {
        _list.Children.Clear();
        if (Rows.Count == 0) { return; }

        var groups = Rows[0].Test.CustomerGroups;
        if (groups.Count > 1) {
            var header = CreateRowGrid();
            var customerLabels = new HorizontalStackLayout { Spacing = CustomerGap };
            foreach (var group in groups) {
                var width = group.Injectors.Count * (IndicatorWidth + InjectorGap) - InjectorGap;
                var label = new Label { Text = group.Name, WidthRequest = width, FontSize = 11, FontAttributes = FontAttributes.Bold, HorizontalTextAlignment = TextAlignment.Center, LineBreakMode = LineBreakMode.WordWrap };
                ToolTipProperties.SetText(label, group.Name);
                customerLabels.Children.Add(label);
            }

            Grid.SetColumn(customerLabels, 2);
            header.Children.Add(customerLabels);
            _list.Children.Add(header);
        }

        foreach (var row in Rows) {
            var grid = CreateRowGrid();
            grid.BindingContext = row;
            var checkbox = new CheckBox { VerticalOptions = LayoutOptions.Start };
            checkbox.SetBinding(CheckBox.IsCheckedProperty, new Binding(nameof(PdfTestSelectionRow.IsSelected), mode: BindingMode.TwoWay));
            SemanticProperties.SetDescription(checkbox, row.Test.Key);
            grid.Children.Add(checkbox);

            var name = new Label { Text = row.Test.Key, Margin = new Thickness(0, 7, 0, 0), LineBreakMode = LineBreakMode.WordWrap };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => { if (!DesktopTextSelection.HasSelectedText(name)) { row.IsSelected = !row.IsSelected; } };
            name.GestureRecognizers.Add(tap);
            Grid.SetColumn(name, 1);
            grid.Children.Add(name);

            var customers = new HorizontalStackLayout { Spacing = CustomerGap, Margin = new Thickness(0, 4, 0, 0) };
            foreach (var group in row.Test.CustomerGroups) {
                var injectors = new HorizontalStackLayout { Spacing = InjectorGap };
                foreach (var injector in group.Injectors) {
                    var indicators = new VerticalStackLayout { Spacing = 2, WidthRequest = IndicatorWidth };
                    foreach (var indicator in injector.Indicators) { indicators.Children.Add(CreateIndicator(indicator)); }
                    injectors.Children.Add(indicators);
                }
                customers.Children.Add(injectors);
            }

            Grid.SetColumn(customers, 2);
            grid.Children.Add(customers);
            _list.Children.Add(grid);
        }
    }

    private static Grid CreateRowGrid() => new() {
        ColumnSpacing = 8,
        ColumnDefinitions = {
            new ColumnDefinition { Width = new GridLength(36) },
            new ColumnDefinition { Width = new GridLength(NameWidth) },
            new ColumnDefinition { Width = GridLength.Auto }
        }
    };

    private View CreateIndicator(PdfTestResultIndicator indicator) {
        View view;
        if (UseStatusIcons) {
            var icon = indicator.ResultColor switch {
                5 => "result-blue",
                6 => "result-green",
                int => "result-red",
                _ => indicator.IsSkipped ? "result-skipped" : "result-empty"
            };

            var button = new ImageButton {
                Source = ImageSource.FromResource($"TestFusion.Maui.ResultImages.{icon}.png", typeof(PdfTestSelectionListView).Assembly),
                BackgroundColor = Colors.Transparent,
                Padding = 0,
                BorderWidth = 0,
                WidthRequest = IndicatorWidth,
                HeightRequest = IndicatorWidth,
                MinimumWidthRequest = 0,
                MinimumHeightRequest = 0,
                Aspect = Aspect.AspectFit
            };
            button.Clicked += (_, _) => TargetRequested?.Invoke(indicator.TargetId);
            view = button;
        } else {
            var button = new Button {
                BackgroundColor = Color.FromArgb(indicator.ResultColor is int color ? AnalysisHelper.GetResultBackgroundColor(color) : "#D9DDE1"),
                BorderColor = Color.FromArgb("#858585"),
                BorderWidth = 1,
                CornerRadius = 2,
                Padding = 0,
                WidthRequest = IndicatorWidth,
                HeightRequest = 15,
                MinimumWidthRequest = 0,
                MinimumHeightRequest = 0
            };
            button.Clicked += (_, _) => TargetRequested?.Invoke(indicator.TargetId);
            view = button;
        }

        ToolTipProperties.SetText(view, indicator.Title);
        SemanticProperties.SetDescription(view, indicator.Title);
        return view;
    }
}
