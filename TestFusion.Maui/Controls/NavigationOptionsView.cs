using Microsoft.Extensions.Localization;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Layouts;
using TestFusion.Maui.Platforms.Windows;
using TestFusion.Core;
using TestFusion.Core.Models;

namespace TestFusion.Maui.Controls;

public sealed class NavigationOptionsView : Border {
    public NavigationOptionsView(string pageKey, PageNavigationSettings settings, IStringLocalizer<SharedResource> localizer, Action edited) {
        BackgroundColor = Color.FromArgb("#F7F7F7");
        Stroke = new SolidColorBrush(Color.FromArgb("#DDDDDD"));
        StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) };
        Padding = 12;

        var page = new Label { Text = GetPageLabel(pageKey, localizer), FontAttributes = FontAttributes.Bold, VerticalOptions = LayoutOptions.Center };
        var options = new FlexLayout { Wrap = FlexWrap.Wrap, AlignItems = FlexAlignItems.Center, JustifyContent = FlexJustify.Start };
        options.Children.Add(Option("←", localizer["DebugNavigationLeft"], settings.ShowBackToLeft, value => { settings.ShowBackToLeft = value; edited(); }));
        options.Children.Add(Option("↑", localizer["DebugNavigationTop"], settings.ShowBackToTop, value => { settings.ShowBackToTop = value; edited(); }));
        options.Children.Add(Option("↖", localizer["DebugNavigationTopLeft"], settings.ShowBackToStart, value => { settings.ShowBackToStart = value; edited(); }));

        var grid = new Grid { ColumnSpacing = 14, RowSpacing = 8 };
        grid.Children.Add(page);
        grid.Children.Add(options);
        Content = grid;
        bool? wide = null;
        void Layout() {
            var next = grid.Width >= 660;
            if (wide == next) { return; }
            wide = next;
            grid.ColumnDefinitions.Clear();
            grid.RowDefinitions.Clear();
            grid.ColumnDefinitions.Add(new ColumnDefinition(next ? new GridLength(180) : GridLength.Star));
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            if (next) { grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star)); }
            else { grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto)); }
            Grid.SetColumn(options, next ? 1 : 0);
            Grid.SetRow(options, next ? 0 : 1);
        }
        grid.SizeChanged += (_, _) => { if (grid.IsLoaded && grid.Handler != null && grid.Width > 0) { Layout(); } };
        grid.Loaded += (_, _) => Layout();
        Layout();
    }

    private static string GetPageLabel(string pageKey, IStringLocalizer<SharedResource> localizer) {
        return pageKey.Split('/')[0] switch {
            "Home" => localizer["SettingsInjectorOverview"].Value,
            "Analysis" => localizer["SettingsSectionAnalysis"].Value,
            "Settings" => localizer["PageTitleSettings"].Value,
            "Debug" => localizer["PageTitleDebug"].Value,
            var page => page
        };
    }

    private static Border Option(string symbol, string label, bool current, Action<bool> update) {
        var checkbox = new CompactCheckBox { IsChecked = current, VerticalOptions = LayoutOptions.Center };
        SemanticProperties.SetDescription(checkbox, label);
        checkbox.CheckedChanged += (_, e) => update(e.Value);
        var text = new Label { Text = $"{symbol}  {label}", VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.WordWrap };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => { if (!DesktopTextSelection.HasSelectedText(text)) { checkbox.IsChecked = !checkbox.IsChecked; } };
        text.GestureRecognizers.Add(tap);
        var content = new HorizontalStackLayout { Spacing = 2 };
        content.Children.Add(checkbox);
        content.Children.Add(text);
        return new Border {
            BackgroundColor = Colors.White, Stroke = new SolidColorBrush(Color.FromArgb("#D0D0D0")),
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) },
            Padding = new Thickness(5, 2, 10, 2), Margin = new Thickness(0, 0, 6, 6), Content = content
        };
    }
}
