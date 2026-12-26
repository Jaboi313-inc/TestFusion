using TestFusion.Maui.Configuration;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Controls;

namespace TestFusion.Maui.Views;

public partial class HomePage : ContentPage {
    private readonly HomeViewModel _viewModel;
    private bool _pageActive;
    private bool _languageRestorePending;
    private View? _homeContent;
    private SkeletonView? _languageSkeleton;

    public HomePage(HomeViewModel viewModel) {
        _viewModel = viewModel;
        InitializeComponent();

        Title = viewModel.Title;
        LimitPicker.ItemDisplayBinding = Binding.Create(static (ReportLimitOption option) => option.Label);
        BindingContext = viewModel;
        SelectionActions.Attach(TableArea, viewModel);
        viewModel.PropertyChanged += (_, e) => {
            if (e.PropertyName == nameof(HomeViewModel.ShowLoadingSkeleton)) { UpdateLoadingSkeleton(); }
        };
    }

    protected override async void OnAppearing() {
        DesktopLanguage.ApplyCurrentCulture();
        base.OnAppearing();
        _pageActive = true;
        if (_languageRestorePending) {
            if (_languageSkeleton != null) { _languageSkeleton.IsVisible = true; }
            return;
        }
        await ShowHomeAsync();
    }

    internal void PrepareLanguageRestore(SkeletonLayout layout, string title) {
        _languageRestorePending = true;
        _homeContent = Content;
        _languageSkeleton = new SkeletonView { Kind = layout };
        SemanticProperties.SetDescription(_languageSkeleton, _viewModel.LoadingText);
        var heading = new Label { Text = title, Style = (Style)Application.Current!.Resources["PageHeading"] };
        var transition = new Grid { Padding = new Thickness(24, 18), RowSpacing = 14, RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        transition.Children.Add(heading);
        Grid.SetRow((BindableObject)_languageSkeleton, 1);
        transition.Children.Add(_languageSkeleton);
        Content = transition;
    }

    internal async Task CompleteLanguageRestoreAsync(bool isCurrent) {
        _languageRestorePending = false;
        if (isCurrent && _pageActive) { await ShowHomeAsync(); }
    }

    private async Task ShowHomeAsync() {
        if (_homeContent is { } content) {
            if (_languageSkeleton != null) { _languageSkeleton.IsVisible = false; }
            _languageSkeleton = null;
            _homeContent = null;
            Content = content;
        }
        UpdateLoadingSkeleton();
        await _viewModel.ReloadAsync();
        if (_pageActive) { await InjectorTable.LoadNavigationAsync(); }
    }

    protected override void OnDisappearing() {
        _pageActive = false;
        if (_languageSkeleton != null) { _languageSkeleton.IsVisible = false; }
        UpdateLoadingSkeleton();
        base.OnDisappearing();
    }

    private void UpdateLoadingSkeleton() => LoadingSkeleton.IsVisible = _pageActive && _homeContent == null && _viewModel.ShowLoadingSkeleton;

    private async void OnLimitChanged(object? sender, EventArgs e) {
        if (_pageActive && !_languageRestorePending && _homeContent == null && sender is Picker { SelectedItem: ReportLimitOption option }) {
            await _viewModel.ChangeLimitAsync(option.Value);
        }
    }
}
