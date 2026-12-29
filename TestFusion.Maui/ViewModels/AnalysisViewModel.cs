using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Core.Enums;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Maui.Configuration;
using TestFusion.Services.Services;

namespace TestFusion.Maui.ViewModels;

public sealed class AnalysisViewModel : ViewModelBase {
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITimeZoneService _timeZoneService;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<AnalysisViewModel> _logger;
    private List<string> _selectedIds = [];
    private int _loadVersion;
    private GeneratedModel? _model;
    private AnalysisComparisonTable? _table;
    private bool _isBusy;
    private bool _isExporting;
    private string _pdfProgressMessage = string.Empty;
    private string _errorMessage = string.Empty;
    private bool _databaseUnavailable;
    private IReadOnlyList<PdfTestSelectionRow> _pdfTests = [];
    private PdfLayoutOption? _selectedPdfLayout;
    private bool _pdfSelectorVisible;
    private bool _useStatusIcons;
    private bool _updatingPdfSelection;

    public AnalysisViewModel(IServiceScopeFactory scopeFactory, ITimeZoneService timeZoneService, IStringLocalizer<SharedResource> localizer, ILogger<AnalysisViewModel> logger) {
        _scopeFactory = scopeFactory;
        _timeZoneService = timeZoneService;
        _localizer = localizer;
        _logger = logger;
        PdfLayouts = Enum.GetValues<PdfLayoutModeEnum>().Select(mode => new PdfLayoutOption(mode, _localizer[$"PDFOption{mode}"])).ToList();

        TogglePdfSelectorCommand = new Command(() => PdfSelectorVisible = !PdfSelectorVisible);
        SelectAllPdfTestsCommand = new Command(() => SelectPdfTests(_ => true));
        SelectNoPdfTestsCommand = new Command(() => SelectPdfTests(_ => false));
        SelectRedPdfTestsCommand = new Command(() => SelectPdfTests(test => test.HasRedResult));
        SelectGreenOrWorsePdfTestsCommand = new Command(() => SelectPdfTests(test => test.HasGreenOrWorse));
    }

    public string Title => _localizer["InjectorComparison"];
    public string EmptyText => _localizer["TestNoResults"];
    public string LoadingText => _localizer["Loading"];
    public int SelectedInjectorCount => _selectedIds.Count;
    public string DetailsText => _localizer["AnalysisValidationShowDetails"];
    public string ExactDifferencesText => _localizer["AnalysisValidationExactDifferences"];
    public string ShowDifferenceText => _localizer["AnalysisValidationGoToDifference"];
    public string DescriptionInfoText => _localizer["AnalysisTestDescriptionInfo"];
    public string DownloadPdfText => _localizer["ButtonPDFDownload"];
    public string SelectAllPdfTestsText => _localizer["PDFSelectAllTests"];
    public string SelectNoPdfTestsText => _localizer["PDFSelectNoTests"];
    public string SelectRedPdfTestsText => _localizer["PDFSelectRedTests"];
    public string SelectGreenOrWorsePdfTestsText => _localizer["PDFSelectGreenOrWorseTests"];
    public string PdfLayoutLabel => _localizer["SettingsPdfDefaultLayout"];
    public string PdfSelectorText => $"{_localizer["PDFSelectedTests"]}: {PdfTests.Count(row => row.IsSelected)}/{PdfTests.Count}  {_localizer[PdfSelectorVisible ? "SymbolTriangleUp" : "SymbolTriangleDown"]}";
    public string SelectAtLeastOneTestText => _localizer["PDFSelectAtLeastOneTest"].Value + _localizer["SymbolDot"].Value;

    public IReadOnlyList<PdfLayoutOption> PdfLayouts { get; }
    public Command TogglePdfSelectorCommand { get; }
    public Command SelectAllPdfTestsCommand { get; }
    public Command SelectNoPdfTestsCommand { get; }
    public Command SelectRedPdfTestsCommand { get; }
    public Command SelectGreenOrWorsePdfTestsCommand { get; }

    public AnalysisComparisonTable? Table {
        get => _table;
        private set {
            if (SetProperty(ref _table, value)) { OnPropertyChanged(nameof(ShowEmpty)); }
        }
    }

    public IReadOnlyList<PdfTestSelectionRow> PdfTests {
        get => _pdfTests;
        private set {
            if (SetProperty(ref _pdfTests, value)) {
                OnPropertyChanged(nameof(PdfSelectorRows));
                NotifyPdfSelectionChanged();
            }
        }
    }

    public PdfLayoutOption? SelectedPdfLayout {
        get => _selectedPdfLayout;
        set {
            if (SetProperty(ref _selectedPdfLayout, value)) { OnPropertyChanged(nameof(CanExportPdf)); }
        }
    }

    public bool PdfSelectorVisible {
        get => _pdfSelectorVisible;
        private set {
            if (SetProperty(ref _pdfSelectorVisible, value)) {
                OnPropertyChanged(nameof(PdfSelectorRows));
                OnPropertyChanged(nameof(PdfSelectorText));
            }
        }
    }

    public IReadOnlyList<PdfTestSelectionRow> PdfSelectorRows => PdfSelectorVisible ? PdfTests : [];

    public bool UseStatusIcons {
        get => _useStatusIcons;
        private set => SetProperty(ref _useStatusIcons, value);
    }

    public bool IsBusy {
        get => _isBusy;
        private set {
            if (SetProperty(ref _isBusy, value)) {
                OnPropertyChanged(nameof(ShowEmpty));
                NotifyPdfSelectionChanged();
            }
        }
    }

    public bool IsExporting {
        get => _isExporting;
        private set {
            if (SetProperty(ref _isExporting, value)) { NotifyPdfSelectionChanged(); }
        }
    }

    public string PdfProgressMessage {
        get => _pdfProgressMessage;
        private set => SetProperty(ref _pdfProgressMessage, value);
    }

    public string ErrorMessage {
        get => _errorMessage;
        private set {
            if (SetProperty(ref _errorMessage, value)) {
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(ShowEmpty));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);
    public bool DatabaseUnavailable {
        get => _databaseUnavailable;
        private set => SetProperty(ref _databaseUnavailable, value);
    }
    public string RetryConnectionText => _localizer["ButtonRetryConnection"];

    public Task RetryConnectionAsync() => IsBusy || IsExporting || !DatabaseUnavailable ? Task.CompletedTask : LoadAsync();
    public bool ShowEmpty => !IsBusy && !HasError && Table == null;
    public bool CanEditPdfOptions => !IsBusy && !IsExporting && _model != null && PdfTests.Count > 0;
    public bool CanExportPdf => CanEditPdfOptions && SelectedPdfLayout != null && PdfTests.Any(row => row.IsSelected);
    public bool ShowPdfSelectionWarning => CanEditPdfOptions && !PdfTests.Any(row => row.IsSelected);

    internal IReadOnlyList<string> SelectedIds => _selectedIds;

    public void SetSelection(IEnumerable<string> selectedIds) {
        _selectedIds = selectedIds.Distinct(StringComparer.Ordinal).ToList();
        _loadVersion++;
        IsBusy = _selectedIds.Count > 0;
        OnPropertyChanged(nameof(SelectedInjectorCount));
        Table = null;
        DatabaseUnavailable = false;
        ErrorMessage = string.Empty;
        ResetPdfOptions();
    }

    public async Task LoadAsync() {
        DesktopLanguage.ApplyCurrentCulture();
        var version = ++_loadVersion;
        var ids = _selectedIds.ToList();
        IsBusy = ids.Count > 0;
        DatabaseUnavailable = false;
        ErrorMessage = string.Empty;
        Table = null;
        ResetPdfOptions();
        if (ids.Count == 0) { return; }

        try {
            var (model, missingReports, table, tests) = await Task.Run(() => BuildComparisonAsync(ids));
            if (version != _loadVersion) { return; }

            if (missingReports || (model != null && model.Injectors.Count != ids.Count)) {
                ErrorMessage = _localizer["TestNoResults"];
            } else if (model == null) {
                ErrorMessage = _localizer["ErrorDiffirentInjectorPartNumber"].Value + _localizer["SymbolDot"].Value;
            } else {
                UseStatusIcons = model.Settings.AnalysisResultIndicatorMode == AnalysisResultIndicatorModeEnum.StatusIcons;
                SelectedPdfLayout = PdfLayouts.FirstOrDefault(option => option.Mode == model.Settings.PdfDefaultLayoutMode) ?? PdfLayouts[0];
                PdfTests = tests.Select(test => new PdfTestSelectionRow(test, OnPdfSelectionChanged)).ToList();
                Table = table;
                _model = model;
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to load injector comparison");
            if (version == _loadVersion) {
                ResetPdfOptions();
                DatabaseUnavailable = DatabaseConnectionFailure.IsUnavailable(exception);
                ErrorMessage = DatabaseUnavailable
                    ? $"{_localizer["DatabaseConnectionUnavailable"]} {_localizer["DatabaseConnectionHint"]}"
                    : _localizer["AnalysisLoadFailed"].Value;
            }
        } finally {
            if (version == _loadVersion) { IsBusy = false; }
        }
    }

    private async Task<(GeneratedModel? Model, bool MissingReports, AnalysisComparisonTable? Table, IReadOnlyList<PdfTestSelectionItem> Tests)> BuildComparisonAsync(List<string> ids) {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<AnalysisWorkflowService>();
        var (model, missingReports) = await service.BuildGeneratedModelAsync(ids);
        if (model == null || missingReports || model.Injectors.Count != ids.Count) { return (model, missingReports, null, []); }

        var table = AnalysisComparisonTableService.Create(model, _localizer, _timeZoneService);
        var tests = AnalysisPdfSelectionService.Create(model, AnalysisDisplayService.Create(model), _localizer);
        return (model, missingReports, table, tests);
    }

    public async Task ExportPdfAsync(Func<byte[], string, Action, Task<bool>> saveAsync) {
        DesktopLanguage.ApplyCurrentCulture();
        if (!CanExportPdf || _model == null || SelectedPdfLayout == null) { return; }

        var model = _model;
        var mode = SelectedPdfLayout.Mode;
        var selectedTests = PdfTests.Where(row => row.IsSelected).Select(row => row.Test.Key).ToList();
        var version = _loadVersion;

        PdfSelectorVisible = false;
        DatabaseUnavailable = false;
        ErrorMessage = string.Empty;
        IsExporting = true;
        PdfProgressMessage = _localizer["PDFProgressGenerating"];

        try {
            var stopwatch = Stopwatch.StartNew();
            var pdf = await Task.Run(() => PDFService.Generate(model, mode, selectedTests, _localizer, _timeZoneService));
            stopwatch.Stop();
            var fileName = PDFService.GetAnalysisFileName(DateTime.Now);

            using var logScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            if (stopwatch.ElapsedMilliseconds >= model.Settings.SlowPdfGenerationMs) {
                _logger.LogWarning("PDF generated for {InjectorCount} injectors and {TestCount} tests, but took longer than expected: {ByteCount} bytes", model.Injectors.Count, selectedTests.Count, pdf.Length);
            } else {
                _logger.LogInformation("PDF generated for {InjectorCount} injectors and {TestCount} tests: {ByteCount} bytes", model.Injectors.Count, selectedTests.Count, pdf.Length);
            }

            if (version == _loadVersion) {
                PdfProgressMessage = _localizer["PDFProgressReady"];
                if (await saveAsync(pdf, fileName, () => PdfProgressMessage = _localizer["PDFProgressSaving"])) {
                    _logger.LogInformation("PDF export saved successfully");
                }
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to export injector comparison PDF");
            if (version == _loadVersion) { ErrorMessage = _localizer["PDFExportFailed"]; }
        } finally {
            PdfProgressMessage = string.Empty;
            IsExporting = false;
        }
    }

    public void ClosePdfSelector() => PdfSelectorVisible = false;

    private void ResetPdfOptions() {
        _model = null;
        PdfTests = [];
        SelectedPdfLayout = null;
        PdfSelectorVisible = false;
        UseStatusIcons = false;
        NotifyPdfSelectionChanged();
    }

    private void SelectPdfTests(Func<PdfTestSelectionItem, bool> predicate) {
        if (!CanEditPdfOptions) { return; }

        _updatingPdfSelection = true;
        try {
            foreach (var row in PdfTests) { row.IsSelected = predicate(row.Test); }
        } finally {
            _updatingPdfSelection = false;
            NotifyPdfSelectionChanged();
        }
    }

    private void OnPdfSelectionChanged() {
        if (!_updatingPdfSelection) { NotifyPdfSelectionChanged(); }
    }

    private void NotifyPdfSelectionChanged() {
        OnPropertyChanged(nameof(PdfSelectorText));
        OnPropertyChanged(nameof(CanEditPdfOptions));
        OnPropertyChanged(nameof(CanExportPdf));
        OnPropertyChanged(nameof(ShowPdfSelectionWarning));
    }
}
