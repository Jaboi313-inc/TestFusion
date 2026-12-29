using TestFusion.Maui.Configuration;
using System.Globalization;
using Microsoft.Extensions.Localization;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Devices;
using Microsoft.Maui.Storage;
using TestFusion.Core;
using TestFusion.Core.Enums;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Controls;
using TestFusion.Maui.Platforms.Windows;

namespace TestFusion.Maui.Views;

using Microsoft.Extensions.Logging;

public partial class SettingsPage : ContentPage, IQueryAttributable {
    private const double MinimumBottomScrollSpace = 24;
    private readonly SettingsEditorViewModel _viewModel;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<SettingsPage> _logger;
    private readonly Dictionary<string, Label> _validationLabels = [];
    private readonly List<(VisualElement Target, Button Button)> _navigation = [];
    private GeneralSettingsEditSession? _session;
    private VerticalStackLayout? _validationOptions;
    private VerticalStackLayout? _workerOptions;
    private VerticalStackLayout? _ruleRows;
    private VerticalStackLayout? _previewRows;
    private Button? _addRuleButton;
    private string? _previewSignature;
    private bool _building;
    private bool _pageActive;
    private bool _focusCarbonX;
    private bool _focusScrollInProgress;
    private int _focusScrollAttempts;
    private readonly BoxView _bottomSpace = new() { HeightRequest = MinimumBottomScrollSpace, BackgroundColor = Colors.Transparent, InputTransparent = true };
    private bool? _compactLayout;
    private readonly IDispatcherTimer _bottomSpaceTimer;
    private Button? _activeNavigationButton;

    internal bool IsProcessing => _viewModel.IsBusy;

    public SettingsPage(SettingsEditorViewModel viewModel, IStringLocalizer<SharedResource> localizer, ILogger<SettingsPage> logger) {
        _viewModel = viewModel;
        _localizer = localizer;
        _logger = logger;
        InitializeComponent();
        SettingsContent.Children.Add(_bottomSpace);

        Title = localizer["PageTitleSettings"];
        Heading.Text = Title;
        Description.Text = Sentence("SettingsDescription");
        SaveButton.Text = localizer["ButtonSave"];
        RetryDatabaseButton.Text = localizer["ButtonRetryConnection"];
        SemanticProperties.SetDescription(LoadingSkeleton, localizer["Loading"]);
        BackButton.Text = localizer["ButtonBack"];
        ResetButton.Text = localizer["ButtonResetDefaults"];
        ExportSettingsButton.Text = localizer["SettingsBackupExport"];
        ImportSettingsButton.Text = localizer["SettingsBackupImport"];
        ImportSettingsHint.Text = localizer["SettingsBackupSaveFirst"];
        ToolTipProperties.SetText(ExportSettingsButton, localizer["SettingsBackupDescription"]);
        ToolTipProperties.SetText(ImportSettingsButton, localizer["SettingsBackupDescription"]);
        SettingsScroll.Scrolled += OnSettingsScrolled;
        _bottomSpaceTimer = Dispatcher.CreateTimer();
        _bottomSpaceTimer.Interval = TimeSpan.FromMilliseconds(120);
        _bottomSpaceTimer.IsRepeating = false;
        _bottomSpaceTimer.Tick += async (_, _) => {
            if (!_pageActive || !IsLoaded || Handler == null) { return; }
            var spaceChanged = UpdateBottomScrollSpace();
            await CompleteCarbonXNavigationAsync(spaceChanged);
        };
        SettingsScroll.SizeChanged += (_, _) => QueueBottomScrollSpace();
        CarbonXCard.SizeChanged += (_, _) => QueueBottomScrollSpace();
        PageLayout.SizeChanged += (_, _) => UpdateLayout();
        SettingsContent.SizeChanged += (_, _) => {
            if (!_building) { UpdateQuickNavigation(SettingsScroll.ScrollY); }
            if (_focusCarbonX) { QueueBottomScrollSpace(); }
        };
        _viewModel.StateChanged += (_, _) => UpdateState();
    }

    public void ApplyQueryAttributes(IDictionary<string, object> query) {
        if (query.TryGetValue("FocusCarbonX", out var value) && value is true) { FocusCarbonX(); }
    }

    internal void FocusCarbonX() {
        _focusScrollAttempts = 0;
        _focusCarbonX = true;
        QueueBottomScrollSpace();
    }

    private async Task CompleteCarbonXNavigationAsync(bool spaceChanged) {
        if (!_focusCarbonX || _focusScrollInProgress || _session == null || _building ||
            !SettingsContent.IsVisible || CarbonXCard.Height <= 0 || SettingsScroll.Height <= 0) { return; }
        if (++_focusScrollAttempts > 20) {
            _focusCarbonX = false;
            _logger.LogWarning("Could not position the CarbonX settings after layout");
            return;
        }

        var position = Math.Max(0, GetSectionOffset(CarbonXCard));
        if (spaceChanged || position + SettingsScroll.Height > SettingsScroll.ContentSize.Height + 2) {
            QueueBottomScrollSpace();
            return;
        }

        _focusScrollInProgress = true;
        try {
            await SettingsScroll.ScrollToAsync(0, position, false);
            if (Math.Abs(SettingsScroll.ScrollY - position) <= 2) {
                _focusCarbonX = false;
                UpdateQuickNavigation(SettingsScroll.ScrollY);
            } else { QueueBottomScrollSpace(); }
        } catch (Exception exception) {
            _focusCarbonX = false;
            _logger.LogWarning(exception, "Could not scroll to the CarbonX settings");
        } finally { _focusScrollInProgress = false; }
    }

    protected override async void OnAppearing() {
        DesktopLanguage.ApplyCurrentCulture();
        base.OnAppearing();
        _pageActive = true;
        UpdateState();
        QueueBottomScrollSpace();
        if (_viewModel.Session == null && await _viewModel.LoadAsync()) { BuildForm(); }
        else if (_viewModel.Session != null && !ReferenceEquals(_session, _viewModel.Session)) { BuildForm(); }
    }

    protected override void OnDisappearing() {
        _pageActive = false;
        _bottomSpaceTimer.Stop();
        LoadingSkeleton.IsVisible = false;
        base.OnDisappearing();
    }

    private async void OnRetryConnectionClicked(object? sender, EventArgs e) {
        if (await _viewModel.RetryConnectionAsync() && _pageActive) { BuildForm(); }
    }

    private async void OnSaveClicked(object? sender, EventArgs e) {
        if (await _viewModel.SaveAsync()) { BuildForm(); }
    }

    private async void OnResetClicked(object? sender, EventArgs e) {
        if (_viewModel.IsBusy || _viewModel.Session == null) { return; }
        var confirmation = _localizer["SettingsResetDefaultsConfirm", _localizer["SymbolQuestionmark"].Value, _localizer["SymbolDot"].Value].Value;
        if (!await DisplayAlertAsync(ResetButton.Text, confirmation, ResetButton.Text, _localizer["ButtonCancel"])) { return; }
        if (await _viewModel.ResetAsync()) { BuildForm(); }
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (!_viewModel.IsBusy && Shell.Current is AppShell shell) { await shell.GoBackAsync(this); }
    }

    private void BuildForm() {
        if (_viewModel.Session is not { } session) { return; }
        _building = true;
        _session = session;
        _validationLabels.Clear();
        _navigation.Clear();
        _activeNavigationButton = null;
        QuickNavigation.Children.Clear();
        foreach (var section in new[] { AnalysisSection, OverviewSection, LimitsSection, SynchronizationSection, NavigationSection, CarbonXSection }) {
            section.Children.Clear();
        }

        BuildAnalysis(session.Model);
        BuildOverview(session.Model);
        BuildResultLimits(session.Model);
        BuildSynchronization(session.Model);
        BuildNavigationSettings(session.Model);
        BuildCarbonX(session.Model);
        ApplyNavigationSettings(session.Model);

        _building = false;
        UpdateState();
        UpdateQuickNavigation(SettingsScroll.ScrollY);
        if (_focusCarbonX) { QueueBottomScrollSpace(); }
    }

    private void BuildAnalysis(SettingsViewModel model) {
        AddHeading(AnalysisSection, "SettingsSectionAnalysis", Sentence("SettingsAnalysisDescription"), 21);
        AddNavigation("SettingsSectionAnalysis", AnalysisSection);

        var comparison = AddSubsection(AnalysisSection, "SettingsSectionComparison", Sentence("SettingsComparisonDescription"));
        AddNavigation("SettingsSectionComparison", comparison, true);
        AddCheck(comparison, "SettingsGroupTestsByBaseName", model.GroupTestsByBaseName, value => model.GroupTestsByBaseName = value, "SettingsGroupTestsByBaseNameDescription");
        AddCheck(comparison, "SettingsShowFullySkippedTests", model.ShowFullySkippedTests, value => model.ShowFullySkippedTests = value, "SettingsShowFullySkippedTestsDescription");
        AddCheck(comparison, "SettingsShowTestDescriptions", model.ShowTestDescriptions, value => model.ShowTestDescriptions = value, "SettingsShowTestDescriptionsDescription");
        AddPicker(comparison, "SettingsAnalysisResultIndicatorMode", Enum.GetValues<AnalysisResultIndicatorModeEnum>(), model.AnalysisResultIndicatorMode,
            option => "SettingsAnalysisResultIndicatorMode" + option, value => model.AnalysisResultIndicatorMode = value, "SettingsAnalysisResultIndicatorModeDescription");
        AddCheck(comparison, "SettingsAnalysisValidationEnabled", model.AnalysisValidationEnabled, value => model.AnalysisValidationEnabled = value, "SettingsAnalysisValidationEnabledDescription");
        _validationOptions = new VerticalStackLayout { Spacing = 8, Margin = new Thickness(40, 0, 0, 4) };
        comparison.Children.Add(_validationOptions);
        AddPicker(_validationOptions, "SettingsAnalysisValidationDisplayMode", Enum.GetValues<AnalysisValidationDisplayModeEnum>(), model.AnalysisValidationDisplayMode,
            option => "AnalysisValidationDisplayMode" + option, value => model.AnalysisValidationDisplayMode = value, "SettingsAnalysisValidationDisplayModeDescription");

        var grouping = AddSubsection(AnalysisSection, "SettingsSectionCustomerGrouping", Sentence("SettingsCustomerGroupingDescription"));
        AddCheck(grouping, "SettingsMatchCustomerName", model.MatchCustomerName, value => model.MatchCustomerName = value, "SettingsMatchCustomerNameDescription");
        AddCheck(grouping, "SettingsMatchCustomerPhone", model.MatchCustomerPhone, value => model.MatchCustomerPhone = value, "SettingsMatchCustomerPhoneDescription");
        AddCheck(grouping, "SettingsMatchCustomerMail", model.MatchCustomerMail, value => model.MatchCustomerMail = value, "SettingsMatchCustomerMailDescription");
        AddCheck(grouping, "SettingsMatchCustomerNotes", model.MatchCustomerNotes, value => model.MatchCustomerNotes = value, "SettingsMatchCustomerNotesDescription");

        var selection = AddSubsection(AnalysisSection, "SettingsSectionTestSelection", Sentence("SettingsTestSelectionDescription"));
        AddNavigation("SettingsSectionTestSelection", selection, true);
        AddDuration(selection, model.SamePartNumberGroupGapValue, Enum.GetValues<TestSelectionTimeUnit>(), model.SamePartNumberGroupGapUnit,
            (value, unit) => { model.SamePartNumberGroupGapValue = value; model.SamePartNumberGroupGapUnit = unit; });
        selection.Children.Add(DescriptionLabel(Sentence("SettingsSelectionWindowDescription")));
        AddValidation(selection, nameof(model.SamePartNumberGroupGapValue));

        var pdf = AddSubsection(AnalysisSection, "SettingsSectionPdfExport", Sentence("SettingsPdfDescription"));
        AddNavigation("SettingsSectionPdfExport", pdf, true);
        AddPicker(pdf, "SettingsPdfDefaultLayout", Enum.GetValues<PdfLayoutModeEnum>(), model.PdfDefaultLayoutMode,
            option => "PDFOption" + option, value => model.PdfDefaultLayoutMode = value, "SettingsPdfDefaultLayoutDescription", width: 400);
        AddNumber(pdf, "SettingsPdfMaxInjectorsPerPage", model.PdfMaxInjectorsPerPage, value => model.PdfMaxInjectorsPerPage = value, nameof(model.PdfMaxInjectorsPerPage));
        pdf.Children.Add(DescriptionLabel(_localizer["SettingsPdfMaxInjectorsPerPageDescription", ApplicationSettings.MinPdfInjectorsPerPage, ApplicationSettings.MaxPdfInjectorsPerPage].Value + _localizer["SymbolDot"].Value));
    }

    private void BuildOverview(SettingsViewModel model) {
        AddHeading(OverviewSection, "SettingsInjectorOverview", _localizer["SettingsInjectorOverviewDescription"], 21);
        AddNavigation("SettingsInjectorOverview", OverviewSection);
        var overview = model.InjectorOverview;
        AddPicker(OverviewSection, "SettingsInjectorActionMode", Enum.GetValues<InjectorActionMode>(), overview.ActionMode,
            mode => $"InjectorActionMode{mode}", mode => overview.ActionMode = mode, "SettingsInjectorActionModeDescription", width: 340);
        AddHeading(OverviewSection, "SettingsInjectorColumns", _localizer["SettingsInjectorColumnsDescription"], 16);
        VerticalStackLayout[] columns = [new() { Spacing = 6 }, new() { Spacing = 6 }];
        OverviewSection.Children.Add(new AdaptiveColumns(200, 2, 220, columns) { ColumnSpacing = 20 });

        AddColumn(0, "InjectorPartNumber", overview.ShowPartNumber, value => overview.ShowPartNumber = value);
        AddColumn(1, "InjectorBrand", overview.ShowBrand, value => overview.ShowBrand = value);
        AddColumn(2, "InjectorType", overview.ShowType, value => overview.ShowType = value);
        AddColumn(3, "InjectorDateTime", overview.ShowDateTime, value => overview.ShowDateTime = value);
        AddColumn(4, "InjectorSerialNumber", overview.ShowSerialNumber, value => overview.ShowSerialNumber = value);
        AddColumn(5, "CustomerName", overview.ShowCustomerName, value => overview.ShowCustomerName = value);
        AddColumn(6, "CustomerPhoneNumber", overview.ShowCustomerPhone, value => overview.ShowCustomerPhone = value);
        AddColumn(7, "CustomerMail", overview.ShowCustomerMail, value => overview.ShowCustomerMail = value);
        AddColumn(8, "CustomerNote", overview.ShowCustomerNotes, value => overview.ShowCustomerNotes = value);
        AddColumn(9, "TestNote", overview.ShowTestNotes, value => overview.ShowTestNotes = value);
        AddValidation(OverviewSection, nameof(model.InjectorOverview));

        void AddColumn(int index, string key, bool current, Action<bool> update) {
            AddCheck(columns[index / 5], key, current, update);
        }
    }

    private void BuildResultLimits(SettingsViewModel model) {
        AddHeading(LimitsSection, "SettingsSectionResultLimits", Sentence("SettingsResultLimitsDescription"), 21);
        AddNavigation("SettingsSectionResultLimits", LimitsSection);
        var limits = model.ResultLimitSettings;
        AddNumber(LimitsSection, "SettingsResultLimitsMaximum", limits.MaxOptions, value => limits.MaxOptions = value, "ResultLimitSettings.MaxOptions");
        LimitsSection.Children.Add(DescriptionLabel(Sentence("SettingsResultLimitsMaximumDescription")));

        AddHeading(LimitsSection, "SettingsResultLimitsRules", Sentence("SettingsResultLimitsRulesDescription"), 16);
        _addRuleButton = new Button { Text = _localizer["SettingsResultLimitsAddRule"], HorizontalOptions = LayoutOptions.Start };
        _addRuleButton.Clicked += (_, _) => InsertRule(limits, limits.Rules.Count);
        LimitsSection.Children.Add(_addRuleButton);
        _ruleRows = new VerticalStackLayout { Spacing = 4 };
        LimitsSection.Children.Add(_ruleRows);
        BuildRuleRows(limits);
        AddValidation(LimitsSection, nameof(model.ResultLimitSettings));

        AddHeading(LimitsSection, "SettingsResultLimitsPreview", Sentence("SettingsResultLimitsPreviewDescription"), 16);
        _previewSignature = null;
        _previewRows = new VerticalStackLayout { Spacing = 4 };
        LimitsSection.Children.Add(_previewRows);
    }

    private void BuildRuleRows(ResultLimitSettings settings) {
        if (_ruleRows == null) { return; }
        _ruleRows.Children.Clear();
        var header = RuleGrid();
        Place(header, FieldLabel("SettingsResultLimitsFrom"), 0, 0);
        Place(header, FieldLabel("SettingsResultLimitsStep"), 1, 0);
        _ruleRows.Children.Add(header);

        foreach (var rule in settings.Rules) {
            var row = RuleGrid();
            Place(row, NumberEntry("SettingsResultLimitsFrom", rule.FromTotal, value => rule.FromTotal = value), 0, 0);
            Place(row, NumberEntry("SettingsResultLimitsStep", rule.Step, value => rule.Step = value), 1, 0);

            var insert = new Button { Text = "+", IsEnabled = settings.Rules.Count < 20, MinimumWidthRequest = 40, Padding = 5 };
            SemanticProperties.SetDescription(insert, _localizer["SettingsResultLimitsInsertBelow"]);
            ToolTipProperties.SetText(insert, _localizer["SettingsResultLimitsInsertBelow"]);
            insert.Clicked += (_, _) => InsertRule(settings, settings.Rules.IndexOf(rule) + 1);
            Place(row, insert, 2, 0);

            var remove = new Button { Text = _localizer["SymbolCross"], IsEnabled = settings.Rules.Count > 1, MinimumWidthRequest = 40, Padding = 5 };
            remove.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb("#A12634"), Color.FromArgb("#FFB4AB"));
            SemanticProperties.SetDescription(remove, _localizer["SettingsResultLimitsRemoveRule"]);
            ToolTipProperties.SetText(remove, _localizer["SettingsResultLimitsRemoveRule"]);
            remove.Clicked += (_, _) => {
                if (!ResultLimitRuleEditor.Remove(settings, settings.Rules.IndexOf(rule))) { return; }
                BuildRuleRows(settings);
                Edited();
            };
            Place(row, remove, 3, 0);
            var index = settings.Rules.IndexOf(rule);
            Place(row, RuleMoveButton(settings, rule, -1, index > 0), 4, 0);
            Place(row, RuleMoveButton(settings, rule, 1, index < settings.Rules.Count - 1), 5, 0);
            _ruleRows.Children.Add(row);
        }
        if (_addRuleButton != null) { _addRuleButton.IsEnabled = settings.Rules.Count < 20; }
    }

    private Button RuleMoveButton(ResultLimitSettings settings, ResultLimitRule rule, int direction, bool enabled) {
        var label = _localizer[direction < 0 ? "SettingsResultLimitsMoveUp" : "SettingsResultLimitsMoveDown"].Value;
        var button = new Button { Text = _localizer[direction < 0 ? "SymbolTriangleUp" : "SymbolTriangleDown"], IsEnabled = enabled, MinimumWidthRequest = 36, Padding = 5 };
        SemanticProperties.SetDescription(button, label);
        ToolTipProperties.SetText(button, label);
        button.Clicked += (_, _) => {
            if (!ResultLimitRuleEditor.Move(settings, settings.Rules.IndexOf(rule), direction)) { return; }
            BuildRuleRows(settings);
            Edited();
        };
        return button;
    }

    private void InsertRule(ResultLimitSettings settings, int index) {
        if (!ResultLimitRuleEditor.Insert(settings, index)) { return; }
        BuildRuleRows(settings);
        Edited();
    }

    private void UpdatePreview(SettingsViewModel model, bool valid) {
        if (_previewRows == null) { return; }
        var signature = valid ? ResultLimitSettings.ToJson(model.ResultLimitSettings) + ":" + model.CurrentTestReportCount : string.Empty;
        if (_previewSignature == signature) { return; }
        _previewSignature = signature;
        _previewRows.Children.Clear();
        if (!valid) { return; }

        var header = PreviewRow(_localizer["SettingsResultLimitsPreviewTotal"], _localizer["SettingsResultLimitsPreviewDropdown"], true);
        _previewRows.Children.Add(header);
        foreach (var row in SettingsValidationHelper.GetResultLimitPreview(model.CurrentTestReportCount, model.ResultLimitSettings)) {
            var total = row.Total.ToString("N0", DesktopLanguage.Culture);
            if (row.Total == model.CurrentTestReportCount) { total += $" ({_localizer["SettingsResultLimitsPreviewCurrent"]})"; }
            var options = string.Join(", ", row.Options.Select(value => value.ToString(DesktopLanguage.Culture)).Append(_localizer["All"].Value));
            _previewRows.Children.Add(PreviewRow(total, options));
        }
    }

    private void BuildSynchronization(SettingsViewModel model) {
        AddHeading(SynchronizationSection, "SettingsSectionWorker", _localizer["SettingsWorkerDescription"], 21);
        AddNavigation("SettingsSectionWorker", SynchronizationSection);
        var worker = model.Worker;
        AddNumber(SynchronizationSection, "SettingsManualMaxReportsPerSync", worker.ManualMaxReportsPerSync,
            value => worker.ManualMaxReportsPerSync = value, "Worker.ManualMaxReportsPerSync", "SettingsMaxReportsPerSyncDescription");

        var automatic = AddSubsection(SynchronizationSection, "SettingsAutomaticSynchronization", _localizer["SettingsAutomaticSynchronizationDescription"]);
        AddCheck(automatic, "SettingsWorkerEnabled", worker.Enabled, value => worker.Enabled = value, "SettingsWorkerEnabledDescription", false);
        _workerOptions = new VerticalStackLayout { Spacing = 10 };
        automatic.Children.Add(_workerOptions);

        _workerOptions.Children.Add(FieldLabel("SettingsWorkerInterval"));
        var duration = DurationSelection.ToDisplay(worker.IntervalMinutes, DurationUnit.Minutes, WorkerSettings.MaximumIntervalMinutes);
        var units = DurationSelection.GetOptions(DurationUnit.Minutes, WorkerSettings.MaximumIntervalMinutes).Select(option => option.Unit).ToArray();
        AddDuration(_workerOptions, duration.Value, units, duration.Unit, (value, unit) => {
            worker.IntervalMinutes = new DurationSelection(value, unit).TryToBaseValue(DurationUnit.Minutes, WorkerSettings.MaximumIntervalMinutes, out var minutes) ? minutes : -1;
        });
        AddValidation(_workerOptions, "Worker.IntervalMinutes");
        AddNumber(_workerOptions, "SettingsAutomaticMaxReportsPerSync", worker.AutomaticMaxReportsPerSync,
            value => worker.AutomaticMaxReportsPerSync = value, "Worker.AutomaticMaxReportsPerSync", "SettingsMaxReportsPerSyncDescription");
    }

    private void BuildNavigationSettings(SettingsViewModel model) {
        AddHeading(NavigationSection, "SettingsSectionNavigation", Sentence("SettingsNavigationDescription"), 21);
        AddNavigation("SettingsSectionNavigation", NavigationSection);
        foreach (var page in model.NavigationPages) {
            NavigationSection.Children.Add(new NavigationOptionsView(page.Key, page.Value, _localizer, Edited));
        }
    }

    private void ApplyNavigationSettings(SettingsViewModel model) {
        var settings = model.NavigationPages.GetValueOrDefault("Settings/Index") ?? new PageNavigationSettings();
        NavigationArrows.Attach(SettingsScroll, new PageNavigationSettings {
            ShowBackToLeft = settings.ShowBackToLeft,
            ShowBackToTop = settings.ShowBackToTop,
            ShowBackToStart = settings.ShowBackToStart
        }, _localizer);
    }

    private async void OnExportSettingsClicked(object? sender, EventArgs e) {
        await _viewModel.ExportAsync(async (data, fileName) => {
            if (!_pageActive || Window is not { } window) { return false; }
            return await DesktopFileSaver.SaveAsync(window, fileName, data);
        });
    }

    private async void OnImportSettingsClicked(object? sender, EventArgs e) {
        if (await _viewModel.ImportAsync(OpenSettingsBackupAsync) && _pageActive) { BuildForm(); }
    }

    private async Task<Stream?> OpenSettingsBackupAsync() {
        var file = await FilePicker.Default.PickAsync(new PickOptions {
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>> { [DevicePlatform.WinUI] = new[] { ".json" } })
        });
        if (file == null || !_pageActive) { return null; }

        if (!await DisplayAlertAsync(_localizer["SettingsBackupImport"], _localizer["SettingsBackupImportConfirm"],
            _localizer["SettingsBackupImport"], _localizer["ButtonCancel"])) { return null; }
        if (!_pageActive) { return null; }
        return await file.OpenReadAsync();
    }

    private void BuildCarbonX(SettingsViewModel model) {
        AddHeading(CarbonXSection, "SettingsSectionCarbonX", Sentence("SettingsCarbonXDescription"), 21);
        AddNavigation("SettingsSectionCarbonX", CarbonXSection);
        var email = new Entry { Text = model.CarbonXEmail ?? string.Empty, Keyboard = Keyboard.Email, WidthRequest = 380, HorizontalOptions = LayoutOptions.Start };
        SemanticProperties.SetDescription(email, _localizer["SettingsCarbonXEmail"]);
        email.TextChanged += (_, e) => { model.CarbonXEmail = string.IsNullOrWhiteSpace(e.NewTextValue) ? null : e.NewTextValue; Edited(); };
        CarbonXSection.Children.Add(FieldLabel("SettingsCarbonXEmail"));
        CarbonXSection.Children.Add(email);

        var password = new Entry { IsPassword = true, Placeholder = _localizer["SettingsCarbonXNewPasswordPlaceholder"], WidthRequest = 380, HorizontalOptions = LayoutOptions.Start, Text = model.NewCarbonXPassword ?? string.Empty };
        SemanticProperties.SetDescription(password, _localizer["SettingsCarbonXPassword"]);
        password.TextChanged += (_, e) => { model.NewCarbonXPassword = e.NewTextValue; Edited(); };
        CarbonXSection.Children.Add(FieldLabel("SettingsCarbonXPassword"));
        CarbonXSection.Children.Add(password);
        if (model.HasCarbonXPassword) { CarbonXSection.Children.Add(DescriptionLabel(Sentence("SettingsCarbonXPasswordStoredDescription"))); }
    }

    private void Edited() {
        if (!_building) { _viewModel.NotifyEdited(); }
    }

    private void UpdateState() {
        var busy = _viewModel.IsBusy;
        var hasForm = _session != null;
        var ready = hasForm && ReferenceEquals(_session, _viewModel.Session);
        var showSkeleton = _pageActive && _viewModel.IsLoading && !hasForm;
        LoadingSkeleton.IsVisible = showSkeleton;
        BusyIndicator.IsRunning = _pageActive && busy && !showSkeleton;
        BusyIndicator.IsVisible = _pageActive && busy && !showSkeleton;
        BackButton.IsEnabled = !busy;
        SettingsContent.IsVisible = hasForm;
        SettingsContent.IsEnabled = ready && !busy;
        NavigationCard.IsVisible = hasForm;
        NavigationCard.IsEnabled = ready && !busy;
        ResetButton.IsEnabled = ready && !busy;
        ExportSettingsButton.IsEnabled = ready && !busy;

        RetryDatabaseButton.IsVisible = _viewModel.DatabaseUnavailable;
        RetryDatabaseButton.IsEnabled = !busy;
        Message.Text = _viewModel.Message;
        Message.FontAttributes = _viewModel.HasError ? FontAttributes.None : FontAttributes.Bold;
        Message.IsVisible = !string.IsNullOrEmpty(Message.Text);
        Message.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb(_viewModel.HasError ? "#B42318" : "#087C3D"), Color.FromArgb(_viewModel.HasError ? "#FFB4AB" : "#90E5A8"));

        if (!ready || _session == null) {
            SaveButton.IsEnabled = false;
            ImportSettingsButton.IsEnabled = false;
            ImportSettingsHint.IsVisible = false;
            return;
        }

        var errors = _session.Validate();
        foreach (var (key, label) in _validationLabels) {
            errors.TryGetValue(key, out var error);
            if (key == "ResultLimitSettings.MaxOptions" && errors.TryGetValue(nameof(SettingsViewModel.ResultLimitSettings), out var limitError) && limitError == "SettingsResultLimitsErrorMaximum") { error = limitError; }
            if (key == nameof(SettingsViewModel.ResultLimitSettings) && error == "SettingsResultLimitsErrorMaximum") { error = null; }
            label.IsVisible = error != null;
            label.Text = error == null ? string.Empty : error == "SettingsPdfMaxInjectorsPerPageRangeError"
                ? _localizer[error, _localizer["SettingsPdfMaxInjectorsPerPage"].Value, ApplicationSettings.MinPdfInjectorsPerPage, ApplicationSettings.MaxPdfInjectorsPerPage].Value
                : _localizer[error].Value;
        }

        SetOptionGroupEnabled(_workerOptions, _session.Model.Worker.Enabled);
        SetOptionGroupEnabled(_validationOptions, _session.Model.AnalysisValidationEnabled);
        UpdatePreview(_session.Model, !errors.ContainsKey(nameof(SettingsViewModel.ResultLimitSettings)));
        var hasChanges = _session.HasChanges;
        SaveButton.IsEnabled = !busy && errors.Count == 0 && hasChanges;
        ImportSettingsButton.IsEnabled = !busy && !hasChanges;
        ImportSettingsHint.IsVisible = hasChanges;
    }

    private static void SetOptionGroupEnabled(VerticalStackLayout? options, bool enabled) {
        if (options == null) { return; }
        options.IsEnabled = enabled;
        options.Opacity = enabled ? 1 : 0.75;
    }

    private void AddCheck(VerticalStackLayout parent, string key, bool value, Action<bool> update, string? descriptionKey = null, bool sentence = true) {
        var check = new CompactCheckBox { IsChecked = value };
        SemanticProperties.SetDescription(check, _localizer[key]);
        check.CheckedChanged += (_, e) => { update(e.Value); Edited(); };
        var labels = new VerticalStackLayout { Spacing = 3, VerticalOptions = LayoutOptions.Center, Padding = new Thickness(0, 3, 0, 3) };
        labels.Children.Add(FieldLabel(key));
        if (descriptionKey != null) { labels.Children.Add(DescriptionLabel(sentence ? Sentence(descriptionKey) : _localizer[descriptionKey].Value)); }
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => {
            if (!check.IsEnabled || _viewModel.IsBusy || labels.Children.OfType<Label>().Any(DesktopTextSelection.HasSelectedText)) { return; }
            check.IsChecked = !check.IsChecked;
        };
        labels.GestureRecognizers.Add(tap);

        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(32)), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 8, Padding = new Thickness(0, 2) };
        Place(row, check, 0, 0);
        Place(row, labels, 1, 0);
        parent.Children.Add(row);
    }

    private void AddNumber(VerticalStackLayout parent, string key, int value, Action<int> update, string? validationKey = null, string? descriptionKey = null) {
        var field = new VerticalStackLayout { Spacing = 6 };
        field.Children.Add(FieldLabel(key));
        field.Children.Add(NumberEntry(key, value, update, true));
        if (validationKey != null) { AddValidation(field, validationKey); }
        if (descriptionKey != null) { field.Children.Add(DescriptionLabel(_localizer[descriptionKey])); }
        parent.Children.Add(field);
    }

    private Entry NumberEntry(string key, int value, Action<int> update, bool compact = false) {
        var entry = new Entry { Keyboard = Keyboard.Numeric, Text = value.ToString(DesktopLanguage.Culture) };
        if (compact) { entry.WidthRequest = 140; entry.HorizontalOptions = LayoutOptions.Start; }
        SemanticProperties.SetDescription(entry, _localizer[key]);
        entry.TextChanged += (_, e) => {
            update(ParseNumber(e.NewTextValue));
            Edited();
        };
        return entry;
    }

    private static int ParseNumber(string? value) => int.TryParse(value, NumberStyles.Integer, DesktopLanguage.Culture, out var parsed) ? parsed : -1;

    private void AddPicker<T>(VerticalStackLayout parent, string key, T[] options, T current, Func<T, string> optionKey, Action<T> update, string descriptionKey, double width = 300) where T : struct, Enum {
        var field = new VerticalStackLayout { Spacing = 6 };
        field.Children.Add(FieldLabel(key));
        var picker = CreatePicker(key, options, current, optionKey);
        picker.WidthRequest = width;
        picker.HorizontalOptions = LayoutOptions.Start;
        picker.SelectedIndexChanged += (_, _) => {
            if (picker.SelectedIndex < 0 || picker.SelectedIndex >= options.Length) { return; }
            update(options[picker.SelectedIndex]);
            Edited();
        };
        field.Children.Add(picker);
        var description = _localizer[descriptionKey].Value;
        var dot = _localizer["SymbolDot"].Value;
        field.Children.Add(DescriptionLabel(description.EndsWith(dot, StringComparison.Ordinal) ? description : description + dot));
        parent.Children.Add(field);
    }

    private Picker CreatePicker<T>(string key, T[] options, T current, Func<T, string> optionKey) where T : struct, Enum {
        var picker = new Picker { ItemsSource = options.Select(option => _localizer[optionKey(option)].Value).ToArray(), SelectedIndex = Array.IndexOf(options, current) };
        SemanticProperties.SetDescription(picker, _localizer[key]);
        return picker;
    }

    private void AddDuration<T>(VerticalStackLayout parent, int value, T[] units, T currentUnit, Action<int, T> update) where T : struct, Enum {
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(140)), new ColumnDefinition(new GridLength(170)) }, ColumnSpacing = 12 };
        var numberField = new VerticalStackLayout { Spacing = 6 };
        var unitField = new VerticalStackLayout { Spacing = 6 };
        numberField.Children.Add(FieldLabel("SettingsSelectionWindowValue"));
        unitField.Children.Add(FieldLabel("SettingsSelectionWindowUnit"));

        var selectedUnit = currentUnit;
        var currentValue = value;
        var entry = NumberEntry("SettingsSelectionWindowValue", value, next => { currentValue = next; update(next, selectedUnit); });
        var picker = CreatePicker("SettingsSelectionWindowUnit", units, currentUnit, unit => "Time" + unit);
        picker.SelectedIndexChanged += (_, _) => {
            if (picker.SelectedIndex < 0 || picker.SelectedIndex >= units.Length) { return; }
            selectedUnit = units[picker.SelectedIndex];
            update(currentValue, selectedUnit);
            Edited();
        };

        numberField.Children.Add(entry);
        unitField.Children.Add(picker);
        Place(row, numberField, 0, 0);
        Place(row, unitField, 1, 0);
        parent.Children.Add(row);
    }

    private void AddHeading(VerticalStackLayout parent, string key, string description, int size) {
        var header = new VerticalStackLayout { Spacing = 4 };
        header.Children.Add(new Label { Text = _localizer[key], FontSize = size, Style = (Style)Resources["SettingsHeading"] });
        header.Children.Add(DescriptionLabel(description));

        parent.Children.Add(header);
    }

    private VerticalStackLayout AddSubsection(VerticalStackLayout parent, string key, string description) {
        var content = new VerticalStackLayout { Spacing = 12 };
        var border = new Border { Style = (Style)Resources["SettingsSubsection"], Content = content };
        parent.Children.Add(border);
        AddHeading(content, key, description, 17);
        return content;
    }

    private void AddValidation(VerticalStackLayout parent, string key) {
        var label = new Label { IsVisible = false, FontSize = 13 };
        label.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#B42318"), Color.FromArgb("#FFB4AB"));
        _validationLabels[key] = label;
        parent.Children.Add(label);
    }

    private void AddNavigation(string key, VisualElement target, bool subsection = false) {
        var button = new Button {
            Text = _localizer[key],
            HorizontalOptions = LayoutOptions.Fill,
            Padding = new Thickness(subsection ? 22 : 12, 9, 10, 9),
            FontAttributes = subsection ? FontAttributes.None : FontAttributes.Bold,
            FontSize = 14,
            BorderWidth = 0,
            CornerRadius = 6
        };
        button.HandlerChanged += (_, _) => {
            if (button.Handler?.PlatformView is Microsoft.UI.Xaml.Controls.Button nativeButton) {
                nativeButton.HorizontalContentAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left;
            }
        };
        var sectionCard = target.Parent is Border border ? border : target;
        button.Clicked += async (_, _) => {
            _focusCarbonX = false;
            HighlightNavigation(button);
            var position = Math.Max(0, GetSectionOffset(sectionCard));
            await SettingsScroll.ScrollToAsync(0, position, true);
        };
        _navigation.Add((sectionCard, button));
        QuickNavigation.Children.Add(button);
    }

    private void QueueBottomScrollSpace() {
        if (!_pageActive) { return; }
        _bottomSpaceTimer.Stop();
        _bottomSpaceTimer.Start();
    }

    private bool UpdateBottomScrollSpace() {
        if (SettingsScroll.Height <= 0 || CarbonXCard.Height <= 0) { return false; }
        var requiredSpace = SettingsScroll.Height - CarbonXCard.Height;
        var bottom = Math.Max(MinimumBottomScrollSpace, Math.Ceiling(Math.Max(SettingsScroll.Height * 0.6, requiredSpace)));
        if (Math.Abs(_bottomSpace.HeightRequest - bottom) < 0.5) { return false; }
        _bottomSpace.HeightRequest = bottom;
        return true;
    }

    private void OnSettingsScrolled(object? sender, ScrolledEventArgs e) => UpdateQuickNavigation(e.ScrollY);

    private void UpdateQuickNavigation(double position) {
        if (_navigation.Count == 0) { return; }
        var active = _navigation[0].Button;
        foreach (var (target, button) in _navigation) {
            if (GetSectionOffset(target) <= position + 25) { active = button; }
        }
        if (position > 0 && position + SettingsScroll.Height >= SettingsScroll.ContentSize.Height - 2) { active = _navigation[^1].Button; }
        HighlightNavigation(active);
    }

    private void HighlightNavigation(Button active) {
        if (_activeNavigationButton == active) { return; }
        _activeNavigationButton = active;

        foreach (var (_, button) in _navigation) {
            var selected = button == active;
            button.SetAppThemeColor(Button.BackgroundColorProperty, Color.FromArgb(selected ? "#EDF8EF" : "#FFFFFF"), Color.FromArgb(selected ? "#253A2B" : "#242424"));
            button.SetAppThemeColor(Button.TextColorProperty, Color.FromArgb(selected ? "#087C3D" : "#333333"), Color.FromArgb(selected ? "#9EE6B4" : "#F0F0F0"));
        }
    }

    private void UpdateLayout() {
        if (PageLayout.Width <= 0) { return; }
        var compact = PageLayout.Width < 880;
        if (_compactLayout == compact) { return; }
        _compactLayout = compact;

        SettingsBody.ColumnDefinitions.Clear();
        SettingsBody.RowDefinitions.Clear();
        HeaderLayout.ColumnDefinitions.Clear();
        HeaderLayout.RowDefinitions.Clear();

        if (compact) {
            SettingsBody.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            SettingsBody.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            SettingsBody.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            HeaderLayout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            HeaderLayout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            HeaderLayout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        } else {
            SettingsBody.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(208)));
            SettingsBody.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            SettingsBody.RowDefinitions.Add(new RowDefinition(GridLength.Star));
            HeaderLayout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            HeaderLayout.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
            HeaderLayout.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        }

        Grid.SetRowSpan((BindableObject)LoadingSkeleton, compact ? 2 : 1);
        Grid.SetColumnSpan((BindableObject)LoadingSkeleton, compact ? 1 : 2);
        Grid.SetRow(SettingsScroll, compact ? 1 : 0);
        Grid.SetRow(NavigationArrows, compact ? 1 : 0);
        Grid.SetColumn(SettingsScroll, compact ? 0 : 1);
        Grid.SetColumn(NavigationArrows, compact ? 0 : 1);
        Grid.SetRow(HeaderActions, compact ? 1 : 0);
        Grid.SetColumn(HeaderActions, compact ? 0 : 1);
        QuickNavigation.Orientation = compact ? StackOrientation.Horizontal : StackOrientation.Vertical;
        NavigationScroll.Orientation = compact ? ScrollOrientation.Horizontal : ScrollOrientation.Vertical;
        NavigationScroll.MaximumHeightRequest = compact ? 52 : double.PositiveInfinity;
        BackupActions.Orientation = compact ? StackOrientation.Horizontal : StackOrientation.Vertical;
    }

    private double GetSectionOffset(VisualElement target) {
        var offset = 0.0;
        for (Element? element = target; element is VisualElement visual && element != SettingsContent; element = element.Parent) {
            offset += visual.Y;
        }
        return offset;
    }

    private string Sentence(string key) => _localizer[key].Value + _localizer["SymbolDot"].Value;

    private Label FieldLabel(string key) => new() { Text = _localizer[key], FontAttributes = FontAttributes.Bold, FontSize = 14, LineBreakMode = LineBreakMode.WordWrap };

    private static Label DescriptionLabel(string text) {
        var label = new Label { Text = text, FontSize = 13, LineBreakMode = LineBreakMode.WordWrap };
        label.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#666666"), Color.FromArgb("#C5C5C5"));
        return label;
    }

    private static Grid RuleGrid() => new() {
        ColumnDefinitions = { new ColumnDefinition(new GridLength(180)), new ColumnDefinition(new GridLength(120)), new ColumnDefinition(new GridLength(46)), new ColumnDefinition(new GridLength(46)), new ColumnDefinition(new GridLength(40)), new ColumnDefinition(new GridLength(40)) },
        ColumnSpacing = 8
    };

    private static Grid PreviewRow(string total, string options, bool heading = false) {
        var attributes = heading ? FontAttributes.Bold : FontAttributes.None;
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(165)), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12, Padding = 10 };
        row.SetAppThemeColor(VisualElement.BackgroundColorProperty, Color.FromArgb(heading ? "#EEEEEE" : "#FFFFFF"), Color.FromArgb(heading ? "#363636" : "#242424"));
        Place(row, new Label { Text = total, FontAttributes = attributes }, 0, 0);
        Place(row, new Label { Text = options, FontAttributes = attributes }, 1, 0);
        return row;
    }

    private static void Place(Grid grid, View view, int column, int row) {
        Grid.SetColumn(view, column);
        Grid.SetRow(view, row);
        grid.Children.Add(view);
    }
}
