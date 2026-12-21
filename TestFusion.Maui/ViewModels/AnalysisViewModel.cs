using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Services.Services;

namespace TestFusion.Maui.ViewModels;

public sealed class AnalysisViewModel(IServiceScopeFactory scopeFactory, ITimeZoneService timeZoneService, IStringLocalizer<SharedResource> localizer, ILogger<AnalysisViewModel> logger) : ViewModelBase {
    private List<string> _selectedIds = [];
    private int _loadVersion;
    private AnalysisComparisonTable? _table;
    private bool _isBusy;
    private string _errorMessage = string.Empty;

    public string Title => localizer["InjectorComparison"];
    public string EmptyText => localizer["TestNoResults"];
    public string DetailsText => localizer["AnalysisValidationShowDetails"];
    public string ExactDifferencesText => localizer["AnalysisValidationExactDifferences"];
    public string ShowDifferenceText => localizer["AnalysisValidationGoToDifference"];
    public string DescriptionInfoText => localizer["AnalysisTestDescriptionInfo"];

    public AnalysisComparisonTable? Table {
        get => _table;
        private set {
            if (SetProperty(ref _table, value)) { OnPropertyChanged(nameof(ShowEmpty)); }
        }
    }

    public bool IsBusy {
        get => _isBusy;
        private set {
            if (SetProperty(ref _isBusy, value)) { OnPropertyChanged(nameof(ShowEmpty)); }
        }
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
    public bool ShowEmpty => !IsBusy && !HasError && Table == null;

    public void SetSelection(IEnumerable<string> selectedIds) {
        _selectedIds = selectedIds.Distinct(StringComparer.Ordinal).ToList();
        _loadVersion++;
        Table = null;
        ErrorMessage = string.Empty;
    }

    public async Task LoadAsync() {
        var version = ++_loadVersion;
        var ids = _selectedIds.ToList();
        IsBusy = ids.Count > 0;
        ErrorMessage = string.Empty;
        Table = null;
        if (ids.Count == 0) { return; }

        try {
            await using var scope = scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<AnalysisWorkflowService>();
            var (model, missingReports) = await service.BuildGeneratedModelAsync(ids);
            if (version != _loadVersion) { return; }

            if (missingReports || (model != null && model.Injectors.Count != ids.Count)) {
                ErrorMessage = localizer["TestNoResults"];
            } else if (model == null) {
                ErrorMessage = localizer["ErrorDiffirentInjectorPartNumber"].Value + localizer["SymbolDot"].Value;
            } else {
                Table = AnalysisComparisonTableService.Create(model, localizer, timeZoneService);
            }
        } catch (Exception exception) {
            logger.LogError(exception, "Failed to load injector comparison");
            if (version == _loadVersion) { ErrorMessage = localizer["AnalysisLoadFailed"]; }
        } finally {
            if (version == _loadVersion) { IsBusy = false; }
        }
    }
}
