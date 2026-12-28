using TestFusion.Maui.Configuration;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Platforms.Windows;
using NativeElement = Microsoft.UI.Xaml.UIElement;
using NativeDependencyObject = Microsoft.UI.Xaml.DependencyObject;
using WinUIInput = Microsoft.UI.Xaml.Input;

namespace TestFusion.Maui.Views;

public partial class AnalysisPage : ContentPage, IQueryAttributable {
    private readonly AnalysisViewModel _viewModel;
    private WinUIInput.PointerEventHandler? _highlightPointerHandler;

    public AnalysisPage(AnalysisViewModel viewModel) {
        InitializeComponent();
        _viewModel = viewModel;
        PdfLayoutPicker.ItemDisplayBinding = Binding.Create(static (PdfLayoutOption option) => option.Label);
        PdfSelectionList.TargetRequested += OnPdfTargetRequested;
        AnalysisBody.SizeChanged += (_, _) => ResizePdfSelectionPanel();
        viewModel.PropertyChanged += (_, e) => {
            if (e.PropertyName == nameof(AnalysisViewModel.PdfSelectorVisible)) { ResizePdfSelectionPanel(); }
        };
        BindingContext = viewModel;
        Title = viewModel.Title;
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue("SelectedIds", out var value) && value is IEnumerable<string> ids) {
            _viewModel.SetSelection(ids);
        }
    }

    protected override async void OnAppearing() {
        DesktopLanguage.ApplyCurrentCulture();
        base.OnAppearing();
        await _viewModel.LoadAsync();
        await ComparisonView.LoadNavigationAsync();
    }

    protected override void OnHandlerChanged() {
        base.OnHandlerChanged();
        if (Handler?.PlatformView is NativeElement view) {
            _highlightPointerHandler = OnPagePointerPressed;
            view.AddHandler(NativeElement.PointerPressedEvent, _highlightPointerHandler, true);
        }
    }

    protected override void OnHandlerChanging(HandlerChangingEventArgs args) {
        if (args.OldHandler?.PlatformView is NativeElement view && _highlightPointerHandler != null) {
            view.RemoveHandler(NativeElement.PointerPressedEvent, _highlightPointerHandler);
            _highlightPointerHandler = null;
        }
        base.OnHandlerChanging(args);
    }

    private void OnPagePointerPressed(object sender, WinUIInput.PointerRoutedEventArgs args) {
        if (args.GetCurrentPoint(null).Properties.IsLeftButtonPressed) {
            ComparisonView.ClearHighlightOutside(args.OriginalSource as NativeDependencyObject);
        }
    }

    private async void OnRetryConnectionClicked(object? sender, EventArgs e) {
        await _viewModel.RetryConnectionAsync();
        if (IsLoaded && Handler != null) { await ComparisonView.LoadNavigationAsync(); }
    }

    private void ResizePdfSelectionPanel() {
        if (!_viewModel.PdfSelectorVisible || AnalysisBody.Width <= 0 || AnalysisBody.Height <= 0) { return; }
        var width = Math.Min(800, AnalysisBody.Width);
        var height = Math.Max(0, Math.Min(700, AnalysisBody.Height - 8));
        if (Math.Abs(PdfSelectionPanel.WidthRequest - width) > 0.5) { PdfSelectionPanel.WidthRequest = width; }
        if (Math.Abs(PdfSelectionPanel.HeightRequest - height) > 0.5) { PdfSelectionPanel.HeightRequest = height; }
    }

    private void OnPdfSelectorOutsideTapped(object? sender, TappedEventArgs e) => _viewModel.ClosePdfSelector();

    private async void OnDownloadPdfClicked(object? sender, EventArgs e) {
        await _viewModel.ExportPdfAsync(async (pdf, fileName, onSaving) => {
            if (Window is not { } window || Shell.Current?.CurrentPage != this) { return false; }
            return await DesktopFileSaver.SaveAsync(window, fileName, pdf, onSaving);
        });
    }

    private async void OnPdfTargetRequested(string targetId) {
        _viewModel.ClosePdfSelector();
        await ComparisonView.ScrollToTargetAsync(targetId);
    }
}
