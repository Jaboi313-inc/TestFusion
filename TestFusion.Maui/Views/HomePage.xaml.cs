using TestFusion.Maui.ViewModels;

namespace TestFusion.Maui.Views;

public partial class HomePage : ContentPage {
    private readonly HomeViewModel _viewModel;
    private bool _pageActive;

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
        base.OnAppearing();
        _pageActive = true;
        UpdateLoadingSkeleton();
        await _viewModel.ReloadAsync();
        if (_pageActive) { await InjectorTable.LoadNavigationAsync(); }
    }

    protected override void OnDisappearing() {
        _pageActive = false;
        UpdateLoadingSkeleton();
        base.OnDisappearing();
    }

    private void UpdateLoadingSkeleton() => LoadingSkeleton.IsVisible = _pageActive && _viewModel.ShowLoadingSkeleton;

    private async void OnLimitChanged(object? sender, EventArgs e) {
        if (sender is Picker { SelectedItem: ReportLimitOption option }) {
            await _viewModel.ChangeLimitAsync(option.Value);
        }
    }
}
