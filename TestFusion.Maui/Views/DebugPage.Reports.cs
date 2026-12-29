using System.Text;
using Microsoft.Extensions.DependencyInjection;
using TestFusion.Core.Enums;
using TestFusion.Core.Helpers;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Maui.Controls;
using TestFusion.Services.Services;

namespace TestFusion.Maui.Views;

public partial class DebugPage {
    private const double DatabaseRowHeight = 98;
    private const double JsonViewerHeight = 430;
    private readonly HashSet<string> _selectedIds = new(StringComparer.Ordinal);
    private Button? _deleteSelected;
    private CheckBox? _selectAll;
    private Label? _selectionCount;
    private readonly Dictionary<string, CheckBox> _databaseChecks = new(StringComparer.Ordinal);
    private bool _updatingChecks;

    private void BuildJsonViewer() {
        JsonSection.Children.Clear();
        HeadingFor(JsonSection, "DebugJsonViewer", "DebugJsonViewerDescription");
        var entry = new Entry { Text = _model.JsonId, Placeholder = T("DebugTestId"), WidthRequest = 400 };
        var results = new VerticalStackLayout { Spacing = 8 };
        var loading = new VerticalStackLayout { Spacing = 8, IsVisible = false };
        var load = new Button { Text = T("DebugViewJson"), Style = (Style)Application.Current!.Resources["PrimaryButton"], IsEnabled = !string.IsNullOrWhiteSpace(entry.Text) };
        load.Clicked += async (_, _) => await LoadJsonAsync();
        entry.TextChanged += (_, e) => { if (CanUpdateView) { load.IsEnabled = !_busy && !string.IsNullOrWhiteSpace(e.NewTextValue); } };
        entry.Completed += async (_, _) => await LoadJsonAsync();
        var row = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };
        entry.Margin = new Thickness(0, 0, 10, 4);
        load.Margin = new Thickness(0, 0, 0, 4);
        row.Children.Add(entry);
        row.Children.Add(load);
        JsonSection.Children.Add(TextLabel(T("DebugTestId"), true));
        JsonSection.Children.Add(row);
        JsonSection.Children.Add(loading);
        JsonSection.Children.Add(results);

        async Task LoadJsonAsync() {
            if (!CanUpdateView || _busy || string.IsNullOrWhiteSpace(entry.Text)) { return; }
            var id = entry.Text.Trim();
            load.IsEnabled = false;
            try {
                await RunAsync(async services => {
                    var json = new DebugViewModel { JsonId = id, TestReports = _model.TestReports };
                    var progressText = TextLabel(T("DebugJsonProgressReadStored"), true, Color.FromArgb("#555555"));
                    progressText.Padding = new Thickness(10, 8);
                    progressText.BackgroundColor = Color.FromArgb("#EEEEEE");
                    loading.Children.Add(progressText);
                    loading.Children.Add(new AdaptiveColumns(300, 3,
                        CreateJsonSkeletonBlock("DebugRawJson"),
                        CreateJsonSkeletonBlock("DebugProcessedJson"),
                        CreateJsonSkeletonBlock("DebugStoredJson")));
                    loading.IsVisible = true;
                    results.IsVisible = false;
                    var acceptProgress = true;
                    var progress = new Progress<ReportJsonLoadStage>(stage => {
                        if (acceptProgress && CanUpdateView) { progressText.Text = T(stage switch {
                            ReportJsonLoadStage.FetchRaw => "DebugJsonProgressFetchRaw",
                            ReportJsonLoadStage.Process => "DebugJsonProgressProcess",
                            ReportJsonLoadStage.CompareStored => "DebugJsonProgressCompareStored",
                            _ => "DebugJsonProgressReadStored"
                        }); }
                    });
                    try {
                        await Task.Run(() => services.GetRequiredService<ReportJsonService>().LoadJsonViewerAsync(json, progress));
                        acceptProgress = false;
                        if (!CanUpdateView) { return; }
                        _model.JsonId = id;
                        RenderJsonResults(results, json);
                    } finally {
                        acceptProgress = false;
                        if (CanUpdateView) {
                            loading.IsVisible = false;
                            loading.Children.Clear();
                            results.IsVisible = true;
                        }
                    }
                });
            } finally { if (CanUpdateView) { load.IsEnabled = !string.IsNullOrWhiteSpace(entry.Text); } }
        }
    }

    private void RenderJsonResults(VerticalStackLayout results, DebugViewModel json) {
        results.Children.Clear();
        if (json.JsonError != null) { results.Children.Add(StatusMessage(Sentence("DebugRawProcessedLoadError", json.JsonError), Error, "#F8D7DA", "#F5C6CB")); }
        if (!json.StoredJsonFound) { results.Children.Add(StatusMessage(Sentence("DebugStoredJsonNotFound", json.JsonId), Warning, "#FFF3CD", "#FFEEBA")); }
        else if (json.ProcessedMatchesStored is bool equal) {
            results.Children.Add(StatusMessage(Sentence(equal ? "DebugProcessedStoredEqual" : "DebugProcessedStoredDifferent"), equal ? Success : Error,
                equal ? "#D4EDDA" : "#F8D7DA", equal ? "#C3E6CB" : "#F5C6CB"));
        }
        results.Children.Add(new AdaptiveColumns(300, 3,
            CreateJsonBlock("DebugRawJson", json.RawJson, "DebugRawJsonLoadFailed", "raw_" + json.JsonId),
            CreateJsonBlock("DebugProcessedJson", json.ProcessedJson, "DebugProcessedJsonLoadFailed", "processed_" + json.JsonId),
            CreateJsonBlock("DebugStoredJson", json.StoredJson, "DebugStoredJsonNotAvailable", "stored_" + json.JsonId)));
    }

    private Border CreateJsonBlock(string titleKey, string? json, string unavailableKey, string fileName) {
        var download = ButtonFor("DebugDownload", () => ExportAsync(SafeJsonFileName(fileName), () => Encoding.UTF8.GetBytes(json!)));
        download.IsEnabled = json != null;
        return CreateJsonPanel(titleKey, download, JsonEditor(json ?? Sentence(unavailableKey), JsonViewerHeight));
    }

    private Border CreateJsonSkeletonBlock(string titleKey) {
        var download = new Button { Text = T("DebugDownload"), IsEnabled = false };
        var skeleton = new SkeletonView { Kind = SkeletonLayout.JsonCode, HeightRequest = JsonViewerHeight };
        SemanticProperties.SetDescription(skeleton, T("Loading"));
        return CreateJsonPanel(titleKey, download, skeleton);
    }

    private Border CreateJsonPanel(string titleKey, Button download, View editor) {
        var block = new VerticalStackLayout { Spacing = 10 };
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 8 };
        row.Children.Add(TextLabel(T(titleKey), true));
        Grid.SetColumn(download, 1);
        row.Children.Add(download);
        block.Children.Add(row);
        block.Children.Add(editor);
        return new Border { Style = (Style)Resources["DebugBlock"], Padding = 12, Content = block };
    }

    private static string SafeJsonFileName(string name) {
        foreach (var character in Path.GetInvalidFileNameChars()) { name = name.Replace(character, '_'); }
        return name + ".json";
    }

    private void BuildFakeReports() {
        FakeSection.Children.Clear();
        HeadingFor(FakeSection, "DebugFakeReports", "DebugFakeReportsDescription");
        var block = Block(FakeSection);
        HeadingFor(block, "DebugFakeReportTitle", "DebugFakeReportStorage", 16);
        block.Children.Add(TextLabel(Sentence("DebugFakeReportPreviewDescription"), color: Color.FromArgb("#666666")));
        var preview = new VerticalStackLayout { Spacing = 8 };
        var loading = new SkeletonView { Kind = SkeletonLayout.Json, HeightRequest = 180, IsVisible = false };
        SemanticProperties.SetDescription(loading, T("Loading"));
        Actions(block,
            ButtonFor("DebugGenerateFakeReport", () => RunAsync(async services => {
                loading.IsVisible = true;
                preview.IsVisible = false;
                try {
                    var report = await Task.Run(() => services.GetRequiredService<DebugOverviewService>().GenerateTemporaryReportAsync(services.GetRequiredService<ITemporaryReportStore>()));
                    if (!CanUpdateView) { return; }
                    if (report.Tests.Count == 0) { SetMessage(Sentence("DebugNoTestReports"), true); return; }
                    if (Shell.Current is AppShell shell) { await shell.OpenDebugAnalysisAsync(this, report.Id); }
                } finally {
                    if (CanUpdateView) {
                        loading.IsVisible = false;
                        preview.IsVisible = true;
                    }
                }
            })),
            ButtonFor("DebugPreviewFakeReport", () => RunAsync(async services => {
                loading.IsVisible = true;
                preview.IsVisible = false;
                try {
                    var json = await Task.Run(async () => {
                        var report = await services.GetRequiredService<DebugOverviewService>().CreateFakeTestReportAsync();
                        return Encoding.UTF8.GetString(JsonHelper.SerializeIndented(report));
                    });
                    if (!CanUpdateView) { return; }
                    preview.Children.Clear();
                    preview.Children.Add(JsonEditor(json));
                } finally {
                    if (CanUpdateView) {
                        loading.IsVisible = false;
                        preview.IsVisible = true;
                    }
                }
            })));
        block.Children.Add(loading);
        block.Children.Add(preview);
    }

    private void BuildDatabase() {
        _resizePagedSections.Remove(DatabaseSection);
        _databaseChecks.Clear();
        _selectAll = null;
        DatabaseSection.Children.Clear();
        _selectedIds.IntersectWith(_model.TestReports.Select(report => report.Id));
        var heading = new VerticalStackLayout { Spacing = 4 };
        HeadingFor(heading, "DebugDatabase");
        heading.Children.Add(TextLabel($"{T("Total")}: {_model.TestReports.Count}", color: Color.FromArgb("#666666")));
        _deleteSelected = ButtonFor("DebugDeleteSelected", () => DeleteReportsAsync(false), "DangerButton");
        var deleteAll = ButtonFor("DebugDeleteAll", () => DeleteReportsAsync(true), "DangerButton");
        deleteAll.IsEnabled = _model.TestReports.Count > 0;
        var headerActions = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center };
        Actions(headerActions, _deleteSelected, deleteAll);
        DatabaseSection.Children.Add(new AdaptiveColumns(320, 2, 360, heading, headerActions));
        _selectAll = new TestFusion.Maui.Controls.CompactCheckBox();
        SemanticProperties.SetDescription(_selectAll, T("DebugSelectAllRows"));
        _selectAll.IsEnabled = _model.TestReports.Count > 0;
        _selectAll.CheckedChanged += (sender, e) => {
            if (!CanUpdateView || _updatingChecks || !ReferenceEquals(sender, _selectAll)) { return; }
            _selectedIds.Clear();
            if (e.Value) { _selectedIds.UnionWith(_model.TestReports.Select(report => report.Id)); }
            UpdateDatabaseSelection();
        };
        var selectionBar = new HorizontalStackLayout { Spacing = 6 };
        selectionBar.Children.Add(_selectAll);
        _selectionCount = TextLabel(T("DebugSelectAllRows"));
        selectionBar.Children.Add(_selectionCount);
        DatabaseSection.Children.Add(selectionBar);

        var rows = new VerticalStackLayout { Spacing = 4 };
        DatabaseSection.Children.Add(rows);
        PagedRows(rows, _model.TestReports, RenderDatabaseRow,
            header: TableRow(DatabaseWidths, TextLabel(string.Empty), TextLabel(T("DebugId"), true),
                TextLabel(T("InjectorDateTime"), true), TextLabel(T("Injector"), true),
                TextLabel(T("Customer"), true), TextLabel(T("FilterSectionTest"), true), TextLabel(T("DebugJson"), true)),
            emptyKey: "DebugNoTestReports", pageChanging: _databaseChecks.Clear, fitSection: DatabaseSection, rowHeight: DatabaseRowHeight);
        UpdateDatabaseSelection();
    }

    private static readonly double[] DatabaseWidths = [0.45, 1.15, 1.05, 1.4, 1.5, 1.3, 1.1];

    private View RenderDatabaseRow(TestReportModel report) {
        var content = new VerticalStackLayout { Spacing = 0 };
        var checkbox = new CompactCheckBox { IsChecked = _selectedIds.Contains(report.Id), HorizontalOptions = LayoutOptions.Center };
        SemanticProperties.SetDescription(checkbox, T("DebugSelectTestReport", report.Id));
        _databaseChecks[report.Id] = checkbox;
        checkbox.CheckedChanged += (_, e) => {
            if (!CanUpdateView || _updatingChecks || !_databaseChecks.TryGetValue(report.Id, out var current) || !ReferenceEquals(current, checkbox)) { return; }
            if (e.Value) { _selectedIds.Add(report.Id); } else { _selectedIds.Remove(report.Id); }
            UpdateDatabaseSelection();
        };

        var details = new VerticalStackLayout { Spacing = 10, IsVisible = false, Padding = 14, BackgroundColor = Color.FromArgb("#EEEEEE") };
        var show = new Button {
            Text = T("SymbolTriangleRight") + " " + T("DebugViewJson"),
            FontSize = 12, Padding = new Thickness(4), BackgroundColor = Colors.Transparent, BorderWidth = 0
        };
        show.Clicked += (_, _) => {
            if (!CanUpdateView) { return; }
            if (details.Children.Count == 0) {
                var heading = new VerticalStackLayout { Spacing = 3 };
                heading.Children.Add(TextLabel(T("DebugJson"), true));
                heading.Children.Add(TextLabel(report.Id, color: Color.FromArgb("#666666")));
                var download = ButtonFor("DebugDownloadJson", () => ExportAsync(SafeJsonFileName("stored_" + report.Id), () => Encoding.UTF8.GetBytes(report.Json)));
                download.HorizontalOptions = LayoutOptions.Start;
                details.Children.Add(new AdaptiveColumns(240, 2, 300, heading, download));
                details.Children.Add(JsonEditor(JsonHelper.FormatJson(report.Json)));
            }
            details.IsVisible = !details.IsVisible;
            show.Text = T(details.IsVisible ? "SymbolTriangleDown" : "SymbolTriangleRight") + " " + T("DebugViewJson");
        };

        var injector = ReportFields((T("InjectorPartNumber"), report.PartNumber), (T("InjectorBrand"), report.PartBrand), (T("InjectorType"), report.PartType));
        var customer = ReportFields((T("CustomerName"), report.CustomerName), (T("CustomerPhoneNumber"), report.CustomerPhone),
            (T("CustomerMail"), report.CustomerMail), (T("CustomerNote"), report.CustomerNotes));
        var test = ReportFields((T("InjectorSerialNumber"), report.InjectorSerialNumber), (T("TestNote"), report.TestNotes));
        var id = CompactText(report.Id, 3);
        id.LineBreakMode = LineBreakMode.CharacterWrap;
        var date = CompactText($"{report.TimeOffTesting:dd-MM-yyyy HH:mm:ss zzz}", 2);
        var row = TableRow(DatabaseWidths, checkbox, id, date, injector, customer, test, show);
        row.HeightRequest = DatabaseRowHeight;
        content.Children.Add(row);
        content.Children.Add(details);
        return content;
    }

    private static VerticalStackLayout ReportFields(params (string Label, string? Value)[] fields) {
        var content = new VerticalStackLayout { Spacing = 2 };
        foreach (var (label, value) in fields) {
            if (string.IsNullOrWhiteSpace(value)) { continue; }
            var text = CompactText($"{label}: {value}");
            text.FontSize = 13;
            text.HeightRequest = 18;
            content.Children.Add(text);
        }
        if (content.Children.Count == 0) { content.Children.Add(TextLabel("—")); }
        return content;
    }

    private void UpdateDatabaseSelection() {
        _updatingChecks = true;
        try {
            foreach (var item in _databaseChecks) { item.Value.IsChecked = _selectedIds.Contains(item.Key); }
            if (_selectAll != null) { _selectAll.IsChecked = _model.TestReports.Count > 0 && _selectedIds.Count == _model.TestReports.Count; }
            if (_selectionCount != null) { _selectionCount.Text = $"{T("DebugSelectAllRows")} ({_selectedIds.Count}/{_model.TestReports.Count})"; }
            if (_deleteSelected != null) { _deleteSelected.IsEnabled = _selectedIds.Count > 0; }
        } finally { _updatingChecks = false; }
    }

    private async Task DeleteReportsAsync(bool all) {
        if (!CanUpdateView || _busy || (!all && _selectedIds.Count == 0)) { return; }
        var confirmation = await DisplayAlertAsync(T("DebugDatabase"), T(all ? "DebugConfirmDeleteAll" : "DebugConfirmDeleteSelected") + T("SymbolQuestionmark"), T(all ? "DebugDeleteAll" : "DebugDeleteSelected"), T("ButtonCancel"));
        if (!confirmation || !CanUpdateView) { return; }
        await RunAsync(async services => {
            var reports = services.GetRequiredService<TestReportService>();
            var count = all ? await reports.DeleteAllAsync() : await reports.DeleteAsync(_selectedIds.ToArray());
            _selectedIds.Clear();
            var overview = await services.GetRequiredService<DebugOverviewService>().GetOverviewAsync();
            if (!CanUpdateView) { return; }
            _model.TestReports = overview.TestReports;
            _model.UniqueTests = overview.UniqueTests;
            _model.DescriptionResources = overview.DescriptionResources;
            BuildDatabase();
            BuildTests();
            BuildJsonViewer();
            SetMessage(all ? Sentence("DebugAllRowsDeleted", count, T("SymbolDot")) : Sentence("DebugSelectedRowsDeleted", count));
        });
    }
}
