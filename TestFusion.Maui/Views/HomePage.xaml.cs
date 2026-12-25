using TestFusion.Maui.ViewModels;

namespace TestFusion.Maui.Views;

public partial class HomePage : ContentPage {
    private readonly HomeViewModel _viewModel;

    public HomePage(HomeViewModel viewModel) {
        _viewModel = viewModel;
        InitializeComponent();

        Title = viewModel.Title;
        LimitPicker.ItemDisplayBinding = Binding.Create(static (ReportLimitOption option) => option.Label);
        BindingContext = viewModel;
        SelectionActions.Attach(TableArea, viewModel);
    }

    protected override async void OnAppearing() {
        base.OnAppearing();
        await _viewModel.ReloadAsync();
        await InjectorTable.LoadNavigationAsync();
    }

    private async void OnLimitChanged(object? sender, EventArgs e) {
        if (sender is Picker { SelectedItem: ReportLimitOption option }) {
            await _viewModel.ChangeLimitAsync(option.Value);
        }
    }
}
