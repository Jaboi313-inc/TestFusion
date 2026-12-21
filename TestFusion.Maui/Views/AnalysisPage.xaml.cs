using TestFusion.Maui.ViewModels;

namespace TestFusion.Maui.Views;

public partial class AnalysisPage : ContentPage, IQueryAttributable {
    private readonly AnalysisViewModel _viewModel;

    public AnalysisPage(AnalysisViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        BindingContext = viewModel;
        Title = viewModel.Title;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue("SelectedIds", out var value) && value is IEnumerable<string> ids) {
            _viewModel.SetSelection(ids);
        }
    }

    protected override async void OnAppearing() {
        base.OnAppearing();
        await _viewModel.LoadAsync();
    }
}
