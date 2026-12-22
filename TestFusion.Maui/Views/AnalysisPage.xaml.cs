using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Platforms.Windows;

namespace TestFusion.Maui.Views;

public partial class AnalysisPage : ContentPage, IQueryAttributable {
    private readonly AnalysisViewModel _viewModel;

    public AnalysisPage(AnalysisViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        PdfLayoutPicker.ItemDisplayBinding = Binding.Create(static (PdfLayoutOption option) => option.Label);
        PdfSelectionList.TargetRequested += OnPdfTargetRequested;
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
        await ComparisonView.LoadNavigationAsync();
    }

    private async void OnDownloadPdfClicked(object? sender, EventArgs e) {
        await _viewModel.ExportPdfAsync(async (pdf, fileName) => {
            if (Window is not { } window || Shell.Current?.CurrentPage != this) { return false; }
            return await DesktopFileSaver.SaveAsync(window, fileName, pdf);
        });
    }

    private async void OnPdfTargetRequested(string targetId) {
        _viewModel.ClosePdfSelector();
        await ComparisonView.ScrollToTargetAsync(targetId);
    }
}
