using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Storage;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Core.Enums;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Maui.Configuration;
using TestFusion.Services.Services;

namespace TestFusion.Maui.ViewModels;

public sealed class HomeViewModel : ViewModelBase {
    private const string ResultLimitPreference = "TestFusion.ResultLimit";
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ITimeZoneService _timeZoneService;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<HomeViewModel> _logger;
    private readonly ISynchronizationStatusService _status;
    private TestReportFilter _appliedFilter = new();
    private List<TestReportModel> _reports = [];
    private readonly HashSet<string> _selectedIds = new(StringComparer.Ordinal);
    private int _samePartNumberGapMinutes = TestSelectionWindow.DefaultMinutes;
    private IReadOnlyList<InjectorOverviewColumn> _visibleColumns = [];
    private InjectorActionMode _actionMode = InjectorActionMode.Disabled;
    private IReadOnlyList<SelectedInjectorItem> _selectedInjectors = [];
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
    private bool _showLoadingSkeleton;
    private bool _hasLoaded;
    private bool _filtersVisible;
    private string _errorMessage = string.Empty;
    private bool _databaseUnavailable;
    private TestReportFilter? _retryFilter;
    private int? _retryLimit;
    private string _synchronizationMessage = string.Empty;
    private string _workerStatusText = string.Empty;
    private bool? _hasCarbonXCredentials;

    public HomeViewModel(IServiceScopeFactory scopeFactory, ITimeZoneService timeZoneService, IStringLocalizer<SharedResource> localizer, ILogger<HomeViewModel> logger, ISynchronizationStatusService status) {
        _scopeFactory = scopeFactory;
        _timeZoneService = timeZoneService;
        _localizer = localizer;
        _logger = logger;
        _status = status;
        _filter = new ReportFilterInput(localizer, NotifyFilterState);

        _savedLimit = ReadSavedLimit();

        PropertyChanged += (_, e) => { if (e.PropertyName == nameof(IsBusy)) { OnPropertyChanged(nameof(CanRefresh)); } };
        ToggleFiltersCommand = new Command(() => FiltersVisible = !FiltersVisible);
        ApplyFiltersCommand = new Command(async () => await ApplyFiltersAsync());
        ClearFiltersCommand = new Command(async () => await ClearFiltersAsync());
        SortCommand = new Command<string>(Sort);
        ResetSortCommand = new Command(ResetSort);
        ClearSelectionCommand = new Command(ClearSelection);
        GenerateAnalysisCommand = new Command(async () => await GenerateAnalysisAsync());
    }

    public Command ToggleFiltersCommand { get; }
    public Command ApplyFiltersCommand { get; }
    public Command ClearFiltersCommand { get; }
    public Command<string> SortCommand { get; }
    public Command ResetSortCommand { get; }
    public Command ClearSelectionCommand { get; }
    public Command GenerateAnalysisCommand { get; }

    public string Title => _localizer["TestResultsOverview"];
    public string ReloadText => _localizer["ButtonRefresh"];
    public string FilterText => $"{_localizer["ButtonFilter"]} {_localizer[FiltersVisible ? "SymbolTriangleUp" : "SymbolTriangleDown"]}";
    public string ApplyFiltersText => _localizer["ButtonApplyFilters"];
    public string ClearFiltersText => _localizer["ButtonClearFilters"];
    public string ClearSelectionText => _localizer["ButtonClearSelected"];
    public string GenerateAnalysisText => _localizer["ButtonGenerateAnalysis"];
    public string ResetSortText => _localizer["ButtonResetSorting"];
    public string ShowText => $"{_localizer["Show"]}:";
    public string PartSectionText => _localizer["FilterSectionPart"];
    public string CustomerSectionText => _localizer["FilterSectionCustomer"];
    public string TestSectionText => _localizer["FilterSectionTest"];
    public string DateSectionText => _localizer["FilterSectionDate"];
    public string EmptyText => _localizer["TestNoResults"];
    public string LoadingText => _localizer["Loading"];
    public string SelectionText => $"{_localizer["InjectorSelectionTitle"]} ({SelectedCount})";
    public string DragHandleText => _localizer["SymbolDragHandle"];
    public string DragHint => _localizer["InjectorDragHint"];
    public string ResetPositionText => _localizer["InjectorResetPosition"];
    public int SelectedCount => _selectedIds.Count;
    public bool ShowStickySelectionCount => ActionMode == InjectorActionMode.StickyTop && SelectedCount > 0;
    public IReadOnlyList<SelectedInjectorItem> SelectedInjectors => _selectedInjectors;

    public InjectorActionMode ActionMode {
        get => _actionMode;
        private set {
            if (SetProperty(ref _actionMode, value)) { OnPropertyChanged(nameof(ShowStickySelectionCount)); }
        }
    }

    public ReportFilterInput Filter {
        get => _filter;
        private set {
            if (SetProperty(ref _filter, value)) { NotifyFilterState(); }
        }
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
                NotifyFilterState();
                OnPropertyChanged(nameof(CanResetSort));
                OnPropertyChanged(nameof(CanClearSelection));
                OnPropertyChanged(nameof(CanGenerateAnalysis));
            }
        }
    }

    public bool ShowLoadingSkeleton {
        get => _showLoadingSkeleton;
        private set => SetProperty(ref _showLoadingSkeleton, value);
    }

    public bool IsNotBusy => !IsBusy;
    public bool CanRefresh => IsNotBusy && HasCarbonXCredentials == true;
    public bool? HasCarbonXCredentials {
        get => _hasCarbonXCredentials;
        private set {
            if (SetProperty(ref _hasCarbonXCredentials, value)) { OnPropertyChanged(nameof(CanRefresh)); }
        }
    }

    internal void InvalidateCredentialsStatus() => HasCarbonXCredentials = null;
    internal bool HasWorkingState => _selectedIds.Count > 0 || _sortColumn != null || _appliedFilter.HasActiveFilters || Filter.ToFilter().HasActiveFilters || FiltersVisible;

    public bool HasLoaded {
        get => _hasLoaded;
        private set => SetProperty(ref _hasLoaded, value);
    }

    public bool ShowResultLimit => HasLoaded && !_appliedFilter.HasActiveFilters;
    public bool CanApplyFilters => IsNotBusy && Filter.ToFilter().HasActiveFilters;
    public bool CanClearFilters => IsNotBusy && (_appliedFilter.HasActiveFilters || Filter.ToFilter().HasActiveFilters);
    public bool CanResetSort => IsNotBusy && _sortColumn != null;
    public bool CanClearSelection => IsNotBusy && _selectedIds.Count > 0;
    public bool CanGenerateAnalysis => CanClearSelection && InjectorSelectionHelper.CanCompare(_reports.Where(report => _selectedIds.Contains(report.Id)));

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
    public bool DatabaseUnavailable {
        get => _databaseUnavailable;
        private set => SetProperty(ref _databaseUnavailable, value);
    }
    public string RetryConnectionText => _localizer["ButtonRetryConnection"];

    private void ClearError() {
        DatabaseUnavailable = false;
        ErrorMessage = string.Empty;
    }

    private void SetError(Exception exception, string fallback, TestReportFilter filter, int? limit = null) {
        DatabaseUnavailable = DatabaseConnectionFailure.IsUnavailable(exception);
        _retryFilter = DatabaseUnavailable ? filter : null;
        _retryLimit = DatabaseUnavailable ? limit : null;
        ErrorMessage = DatabaseUnavailable
            ? $"{_localizer["DatabaseConnectionUnavailable"]} {_localizer["DatabaseConnectionHint"]}"
            : _localizer[fallback].Value;
    }

    public Task RetryConnectionAsync() => IsBusy || !DatabaseUnavailable
        ? Task.CompletedTask
        : LoadAsync(_retryFilter ?? _appliedFilter, _retryLimit);

    public string SynchronizationMessage {
        get => _synchronizationMessage;
        private set {
            if (SetProperty(ref _synchronizationMessage, value)) {
                OnPropertyChanged(nameof(HasSynchronizationMessage));
            }
        }
    }

    public bool HasSynchronizationMessage => !string.IsNullOrEmpty(SynchronizationMessage);

    public string WorkerStatusText {
        get => string.IsNullOrEmpty(_workerStatusText) ? LoadingText : _workerStatusText;
        private set => SetProperty(ref _workerStatusText, value);
    }

    public async Task RefreshSynchronizationStatusAsync(CancellationToken cancellationToken = default) {
        try {
            var status = await _status.GetAsync(cancellationToken);
            if (!cancellationToken.IsCancellationRequested) {
                DesktopLanguage.ApplyCurrentCulture();
                HasCarbonXCredentials = status.HasCarbonXCredentials;
                WorkerStatusText = SynchronizationStatusDisplay.Format(status, _localizer, _timeZoneService);
                if (status.DatabaseUnavailable && !IsBusy && !HasError) {
                    _retryFilter = _appliedFilter;
                    _retryLimit = _currentLimit;
                    DatabaseUnavailable = true;
                    ErrorMessage = $"{_localizer["DatabaseConnectionUnavailable"]} {_localizer["DatabaseConnectionHint"]}";
                }
            }
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { }
        catch (Exception exception) {
            _logger.LogWarning(exception, "Could not display synchronization status");
            if (!cancellationToken.IsCancellationRequested) {
                HasCarbonXCredentials = null;
                WorkerStatusText = $"{_localizer["SynchronizationWorkerStatus"]}: {_localizer["SynchronizationWorkerUnavailable"]}";
            }
        }
    }

    public Task ReloadAsync() => LoadAsync(_appliedFilter, showSkeleton: !HasLoaded);

    internal async Task RefreshAsync(Func<Task> showMissingCredentialsAsync) {
        DesktopLanguage.ApplyCurrentCulture();
        if (!CanRefresh) {
            return;
        }

        IsBusy = true;
        ClearError();
        SynchronizationMessage = string.Empty;
        var missingCredentials = false;

        try {
            await using (var scope = _scopeFactory.CreateAsyncScope()) {
                var credentials = await scope.ServiceProvider.GetRequiredService<ISettingsService>().GetCarbonXCredentialsAsync();
                if (!credentials.IsConfigured) { throw new MissingCarbonXCredentialsException(); }
            }

            ShowLoadingSkeleton = true;
            SynchronizationMessage = _localizer["SynchronizationInProgress"];
            var storedCount = await Task.Run(async () => {
                await using var scope = _scopeFactory.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<ISyncService>().RunSync(automatic: false);
            });

            SynchronizationMessage = _localizer["SynchronizationCompleted", storedCount];
            await LoadReportsAsync(_appliedFilter);
        } catch (MissingCarbonXCredentialsException) {
            HasCarbonXCredentials = false;
            missingCredentials = true;
            SynchronizationMessage = string.Empty;
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to synchronize reports");
            SynchronizationMessage = string.Empty;
            SetError(exception, "SynchronizationFailed", _appliedFilter);
        } finally {
            ShowLoadingSkeleton = false;
            IsBusy = false;
        }
        if (missingCredentials) { await showMissingCredentialsAsync(); }
    }

    public Task ChangeLimitAsync(int limit) {
        return IsBusy || _appliedFilter.HasActiveFilters || limit == _currentLimit
            ? Task.CompletedTask
            : LoadAsync(_appliedFilter, limit);
    }

    private void NotifyFilterState() {
        OnPropertyChanged(nameof(CanApplyFilters));
        OnPropertyChanged(nameof(CanClearFilters));
    }

    private Task ApplyFiltersAsync() {
        if (!CanApplyFilters) {
            return Task.CompletedTask;
        }

        if (Filter.DateFrom.HasValue && Filter.DateTo.HasValue && Filter.DateFrom.Value.Date > Filter.DateTo.Value.Date) {
            DatabaseUnavailable = false;
            ErrorMessage = _localizer["InjectorOverviewInvalidDateRange"];
            return Task.CompletedTask;
        }

        return LoadAsync(Filter.ToFilter());
    }

    private Task ClearFiltersAsync() {
        if (!CanClearFilters) { return Task.CompletedTask; }

        Filter = new ReportFilterInput(_localizer, NotifyFilterState);
        if (_appliedFilter.HasActiveFilters || DatabaseUnavailable) { return LoadAsync(Filter.ToFilter()); }
        if (ErrorMessage == _localizer["InjectorOverviewInvalidDateRange"].Value) { ClearError(); }
        return Task.CompletedTask;
    }

    private async Task LoadAsync(TestReportFilter filter, int? requestedLimit = null, bool showSkeleton = true) {
        DesktopLanguage.ApplyCurrentCulture();
        if (IsBusy) {
            return;
        }

        IsBusy = true;
        ShowLoadingSkeleton = showSkeleton;
        ClearError();
        SynchronizationMessage = string.Empty;

        try {
            await LoadReportsAsync(filter, requestedLimit);
        } finally {
            ShowLoadingSkeleton = false;
            IsBusy = false;
        }
    }

    private async Task LoadReportsAsync(TestReportFilter filter, int? requestedLimit = null) {
        try {
            var savedLimit = _savedLimit;
            var result = await Task.Run(async () => {
                await using var scope = _scopeFactory.CreateAsyncScope();
                var service = scope.ServiceProvider.GetRequiredService<TestReportService>();
                return await service.GetReportListAsync(filter, requestedLimit, savedLimit);
            });

            _appliedFilter = filter;
            _reports = result.Reports;
            _selectedIds.IntersectWith(_reports.Select(report => report.Id));
            _samePartNumberGapMinutes = result.SamePartNumberGroupGapMinutes;
            _visibleColumns = result.InjectorOverview.GetVisibleColumns();
            ActionMode = result.InjectorOverview.ActionMode;
            _currentLimit = result.SelectedLimit;

            if (_sortColumn != null && !_visibleColumns.Any(column => column.Key == _sortColumn)) {
                _sortColumn = null;
                _sortDescending = false;
            }

            Limits = result.AllowedLimits.Select(value => new ReportLimitOption(value, value.ToString(DesktopLanguage.Culture)))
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
            SetError(exception, "InjectorOverviewLoadFailed", filter, requestedLimit);
            OnPropertyChanged(nameof(SelectedLimit));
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
        DesktopLanguage.ApplyCurrentCulture();
        var sortColumn = _visibleColumns.FirstOrDefault(column => column.Key == _sortColumn);
        var sorted = InjectorOverviewSortHelper.Sort(_reports, sortColumn, _sortDescending);

        var columns = _visibleColumns.Select(column => {
            var symbolKey = column.Key == _sortColumn
                ? _sortDescending ? "SymbolTriangleDown" : "SymbolTriangleUp"
                : "SymbolArrowUpDown";

            return new InjectorTableColumn(column.Key, $"{_localizer[column.LabelKey]} {_localizer[symbolKey]}");
        }).ToList();

        var rows = sorted.Select(report => new InjectorTableRow(report,
            _visibleColumns.Select(column => column.GetDisplayValue(report, date => _timeZoneService.FormatForUser(date))).ToArray(), ChangeSelection, SelectGroup)).ToList();

        if (!Columns.Select(column => column.Key).SequenceEqual(columns.Select(column => column.Key))) {
            Rows = [];
        }

        if (!Columns.SequenceEqual(columns)) {
            Columns = columns;
        }

        Rows = rows;
        UpdateSelectionState();
        OnPropertyChanged(nameof(CanResetSort));
    }

    private void ChangeSelection(InjectorTableRow row, bool selected) {
        if (IsBusy || !Rows.Contains(row)) {
            return;
        }

        if (selected) {
            var selection = _reports.Where(report => _selectedIds.Contains(report.Id)).Append(row.Report);
            if (!InjectorSelectionHelper.CanCompare(selection)) {
                DatabaseUnavailable = false;
                ErrorMessage = _localizer["ErrorDiffirentInjectorPartNumber"].Value + _localizer["SymbolDot"].Value;
                return;
            }

            _selectedIds.Add(row.Report.Id);
        } else {
            _selectedIds.Remove(row.Report.Id);
        }

        UpdateSelectionState();
    }

    private void SelectGroup(InjectorTableRow row, bool timeOnly) {
        if (IsBusy || !Rows.Contains(row) || !_selectedIds.Contains(row.Report.Id)) {
            return;
        }

        var options = InjectorSelectionHelper.GetOptions(Rows.Select(item => item.Report), _selectedIds, _samePartNumberGapMinutes);
        if (timeOnly ? !options.CanSelectTimeGroup : !options.CanSelectAll) {
            return;
        }

        _selectedIds.UnionWith((timeOnly ? options.SameTimeGroup : options.SamePartNumber).Select(report => report.Id));
        UpdateSelectionState();
    }

    private void ClearSelection() {
        if (IsBusy) {
            return;
        }

        _selectedIds.Clear();
        UpdateSelectionState();
    }

    private void UpdateSelectionState() {
        var options = InjectorSelectionHelper.GetOptions(Rows.Select(row => row.Report), _selectedIds, _samePartNumberGapMinutes);
        var first = options.Selected.FirstOrDefault();
        var selectAllText = options.CanSelectAll ? $"{_localizer["ButtonSelectAllSamePartNumber"]}\n{_localizer["Total"]}: {options.SamePartNumber.Count}" : string.Empty;
        var selectTimeText = options.CanSelectTimeGroup ? $"{_localizer["ButtonSelectSamePartNumberWithTimeRestraint"]} {TimeWindowDisplayHelper.FormatTimeWindow(_samePartNumberGapMinutes, _localizer)}\n{_localizer["Total"]}: {options.SameTimeGroup.Count}" : string.Empty;

        foreach (var row in Rows) {
            var isFirst = row.Report.Id == first?.Id;
            row.UpdateSelection(_selectedIds.Contains(row.Report.Id), first == null || row.Report.PartNumber == first.PartNumber,
                isFirst ? selectAllText : string.Empty, isFirst ? selectTimeText : string.Empty);
        }

        _selectedInjectors = ActionMode == InjectorActionMode.SelectionSidebar ? BuildSelectedInjectors() : [];
        OnPropertyChanged(nameof(SelectedInjectors));
        OnPropertyChanged(nameof(SelectedCount));
        OnPropertyChanged(nameof(SelectionText));
        OnPropertyChanged(nameof(ShowStickySelectionCount));
        OnPropertyChanged(nameof(CanClearSelection));
        OnPropertyChanged(nameof(CanGenerateAnalysis));
    }

    private IReadOnlyList<SelectedInjectorItem> BuildSelectedInjectors() {
        var identifiers = _visibleColumns.Select((column, index) => (column.Key, Index: index))
            .Where(column => column.Key is "partnumber" or "serialnumber" or "datetime" or "brand" or "type")
            .Select(column => column.Index).ToArray();
        return Rows.Where(row => _selectedIds.Contains(row.Report.Id)).Select((row, index) => {
            var values = (identifiers.Length > 0 ? identifiers.Select(i => row.Cells[i]) : row.Cells)
                .Select(value => value.Trim()).Where(value => value.Length > 0);
            var label = string.Join(" · ", values);
            label = $"{index + 1}. {(label.Length == 0 ? row.Report.Id : label)}";
            return new SelectedInjectorItem(label, $"{_localizer["InjectorRemoveSelection"]}: {label}", _localizer["SymbolCross"],
                new Command(() => ChangeSelection(row, false)));
        }).ToList();
    }

    private async Task GenerateAnalysisAsync() {
        if (!CanGenerateAnalysis) {
            return;
        }

        var ids = Rows.Where(row => _selectedIds.Contains(row.Report.Id)).Select(row => row.Report.Id).ToList();
        IsBusy = true;
        try {
            if (Shell.Current is AppShell shell) {
                await shell.OpenAnalysisAsync(ids);
            }
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to open injector comparison");
            SetError(exception, "AnalysisLoadFailed", _appliedFilter);
        } finally {
            IsBusy = false;
        }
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
