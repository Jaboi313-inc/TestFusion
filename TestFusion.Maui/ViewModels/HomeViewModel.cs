using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Services.Services;

namespace TestFusion.Maui.ViewModels;

public sealed class HomeViewModel : ViewModelBase {
    private const string ResultLimitPreference = "TestFusion.ResultLimit";
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITimeZoneService _timeZoneService;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<HomeViewModel> _logger;
    private TestReportFilter _appliedFilter = new();
    private List<TestReportModel> _reports = [];
    private IReadOnlyList<InjectorOverviewColumn> _visibleColumns = [];
    private string? _sortColumn;
    private bool _sortDescending;
    private int? _savedLimit;
    private int? _currentLimit;
    private ReportFilterInput _filter;
    private IReadOnlyList<InjectorTableColumn> _columns = [];
    private IReadOnlyList<InjectorTableRow> _rows = [];
    private List<ReportLimitOption> _limits = [];
    private ReportLimitOption? _selectedLimit;
    private bool _isBusy;
    private bool _hasLoaded;
    private bool _filtersVisible;
    private string _errorMessage = string.Empty;

    public HomeViewModel(IServiceScopeFactory scopeFactory, ITimeZoneService timeZoneService, IStringLocalizer<SharedResource> localizer, ILogger<HomeViewModel> logger) {
        _scopeFactory = scopeFactory;
        _timeZoneService = timeZoneService;
        _localizer = localizer;
        _logger = logger;
        _filter = new ReportFilterInput(localizer);

        _savedLimit = ReadSavedLimit();

        ReloadCommand = new Command(async () => await ReloadAsync());
        ToggleFiltersCommand = new Command(() => FiltersVisible = !FiltersVisible);
        ApplyFiltersCommand = new Command(async () => await ApplyFiltersAsync());
        ClearFiltersCommand = new Command(async () => await ClearFiltersAsync());
        SortCommand = new Command<string>(Sort);
        ResetSortCommand = new Command(ResetSort);
    }

    public Command ReloadCommand { get; }
    public Command ToggleFiltersCommand { get; }
    public Command ApplyFiltersCommand { get; }
    public Command ClearFiltersCommand { get; }
    public Command<string> SortCommand { get; }
    public Command ResetSortCommand { get; }

    public string Title => _localizer["TestResultsOverview"];
    public string ReloadText => _localizer["ButtonRefresh"];
    public string FilterText => $"{_localizer["ButtonFilter"]} {_localizer[FiltersVisible ? "SymbolTriangleUp" : "SymbolTriangleDown"]}";
    public string ApplyFiltersText => _localizer["ButtonApplyFilters"];
    public string ClearFiltersText => _localizer["ButtonClearFilters"];
    public string ResetSortText => _localizer["ButtonResetSorting"];
    public string ShowText => $"{_localizer["Show"]}:";
    public string PartSectionText => _localizer["FilterSectionPart"];
    public string CustomerSectionText => _localizer["FilterSectionCustomer"];
    public string TestSectionText => _localizer["FilterSectionTest"];
    public string DateSectionText => _localizer["FilterSectionDate"];
    public string EmptyText => _localizer["TestNoResults"];

    public ReportFilterInput Filter {
        get => _filter;
        private set => SetProperty(ref _filter, value);
    }

    public IReadOnlyList<InjectorTableColumn> Columns {
        get => _columns;
        private set => SetProperty(ref _columns, value);
    }

    public IReadOnlyList<InjectorTableRow> Rows {
        get => _rows;
        private set => SetProperty(ref _rows, value);
    }

    public List<ReportLimitOption> Limits {
        get => _limits;
        private set => SetProperty(ref _limits, value);
    }

    public ReportLimitOption? SelectedLimit {
        get => _selectedLimit;
        private set {
            _selectedLimit = value;
            OnPropertyChanged();
        }
    }

    public bool IsBusy {
        get => _isBusy;
        private set {
            if (SetProperty(ref _isBusy, value)) {
                OnPropertyChanged(nameof(IsNotBusy));
                OnPropertyChanged(nameof(CanResetSort));
            }
        }
    }

    public bool IsNotBusy => !IsBusy;

    public bool HasLoaded {
        get => _hasLoaded;
        private set => SetProperty(ref _hasLoaded, value);
    }

    public bool ShowResultLimit => HasLoaded && !_appliedFilter.HasActiveFilters;
    public bool CanResetSort => IsNotBusy && _sortColumn != null;

    public bool FiltersVisible {
        get => _filtersVisible;
        private set {
            if (SetProperty(ref _filtersVisible, value)) {
                OnPropertyChanged(nameof(FilterText));
            }
        }
    }

    public string ErrorMessage {
        get => _errorMessage;
        private set {
            if (SetProperty(ref _errorMessage, value)) {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    public Task ReloadAsync() => LoadAsync(_appliedFilter);

    public Task ChangeLimitAsync(int limit) {
        return IsBusy || _appliedFilter.HasActiveFilters || limit == _currentLimit
            ? Task.CompletedTask
            : LoadAsync(_appliedFilter, limit);
    }

    private Task ApplyFiltersAsync() {
        if (IsBusy) {
            return Task.CompletedTask;
        }

        if (Filter.DateFrom.HasValue && Filter.DateTo.HasValue && Filter.DateFrom.Value.Date > Filter.DateTo.Value.Date) {
            ErrorMessage = _localizer["InjectorOverviewInvalidDateRange"];
            return Task.CompletedTask;
        }

        return LoadAsync(Filter.ToFilter());
    }

    private Task ClearFiltersAsync() {
        if (IsBusy) {
            return Task.CompletedTask;
        }

        Filter = new ReportFilterInput(_localizer);
        return LoadAsync(Filter.ToFilter());
    }

    private async Task LoadAsync(TestReportFilter filter, int? requestedLimit = null) {
        if (IsBusy) {
            return;
        }

        IsBusy = true;
        ErrorMessage = string.Empty;

        try {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var service = scope.ServiceProvider.GetRequiredService<TestReportService>();
            var result = await service.GetReportListAsync(filter, requestedLimit, _savedLimit);

            _appliedFilter = filter;
            _reports = result.Reports;
            _visibleColumns = result.InjectorOverview.GetVisibleColumns();
            _currentLimit = result.SelectedLimit;

            if (_sortColumn != null && !_visibleColumns.Any(column => column.Key == _sortColumn)) {
                _sortColumn = null;
                _sortDescending = false;
            }

            Limits = result.AllowedLimits.Select(value => new ReportLimitOption(value, value.ToString(CultureInfo.CurrentCulture)))
                .Append(new ReportLimitOption(0, $"{_localizer["All"]} ({result.TotalCount})")).ToList();
            SelectedLimit = Limits.FirstOrDefault(option => option.Value == result.SelectedLimit);

            UpdateDisplay();

            if (result.RequestedLimitAccepted) {
                _savedLimit = result.SelectedLimit;
                SaveLimit(result.SelectedLimit);
            }

            HasLoaded = true;
            OnPropertyChanged(nameof(ShowResultLimit));
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to load injector reports");
            ErrorMessage = _localizer["InjectorOverviewLoadFailed"];
            OnPropertyChanged(nameof(SelectedLimit));
        } finally {
            IsBusy = false;
        }
    }

    private void Sort(string? key) {
        if (IsBusy || !_visibleColumns.Any(column => column.Key == key)) {
            return;
        }

        _sortDescending = _sortColumn == key && !_sortDescending;
        _sortColumn = key;
        UpdateDisplay();
    }

    private void ResetSort() {
        if (IsBusy) {
            return;
        }

        _sortColumn = null;
        _sortDescending = false;
        UpdateDisplay();
    }

    private void UpdateDisplay() {
        var sortColumn = _visibleColumns.FirstOrDefault(column => column.Key == _sortColumn);
        var sorted = InjectorOverviewSortHelper.Sort(_reports, sortColumn, _sortDescending);

        var columns = _visibleColumns.Select(column => {
            var symbolKey = column.Key == _sortColumn
                ? _sortDescending ? "SymbolTriangleDown" : "SymbolTriangleUp"
                : "SymbolArrowUpDown";

            return new InjectorTableColumn(column.Key, $"{_localizer[column.LabelKey]} {_localizer[symbolKey]}");
        }).ToList();

        var rows = sorted.Select(report => new InjectorTableRow(report,
            _visibleColumns.Select(column => column.GetDisplayValue(report, date => _timeZoneService.FormatForUser(date))).ToArray())).ToList();

        if (!Columns.Select(column => column.Key).SequenceEqual(columns.Select(column => column.Key))) {
            Rows = [];
        }

        if (!Columns.SequenceEqual(columns)) {
            Columns = columns;
        }

        Rows = rows;

        OnPropertyChanged(nameof(CanResetSort));
    }

    private int? ReadSavedLimit() {
        try {
            var limit = Preferences.Default.Get(ResultLimitPreference, -1);
            return limit >= 0 ? limit : null;
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Failed to read the saved report limit");
            return null;
        }
    }

    private void SaveLimit(int limit) {
        try {
            Preferences.Default.Set(ResultLimitPreference, limit);
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Failed to save the report limit");
        }
    }
}
