using System.Text;
using Microsoft.Extensions.DependencyInjection;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Maui.Controls;
using TestFusion.Services.Services;

namespace TestFusion.Maui.Views;

public partial class DebugPage {
    private const double LogRowHeight = 72;
    private string? _logApplication;
    private string? _logCategory;
    private string? _logLevel;
    private string? _logSearch;
    private int _logsBuildVersion;

    private void BuildLogs() {
        var version = ++_logsBuildVersion;
        _resizePagedSections.Remove(LogsSection);
        LogsSection.Children.Clear();
        var heading = new VerticalStackLayout { Spacing = 4 };
        HeadingFor(heading, "Logs", "DebugLogsDescription");
        var rows = new VerticalStackLayout { Spacing = 6 };
        var loading = new SkeletonView { Kind = SkeletonLayout.Logs, HeightRequest = 216, IsVisible = false };
        SemanticProperties.SetDescription(loading, T("Loading"));
        var refresh = ButtonFor("ButtonRefresh", () => RunAsync(async services => {
            loading.HeightRequest = Math.Max(216, double.IsFinite(rows.Height) ? rows.Height : 0);
            loading.IsVisible = true;
            rows.IsVisible = false;
            try {
                var overview = services.GetRequiredService<DebugOverviewService>();
                var refreshedLogs = await Task.Run(() => overview.LoadLogs(_logDirectory, 500));
                if (!CanUpdateView) { return; }
                _model.Logs = refreshedLogs;
                BuildLogs();
            } finally {
                if (CanUpdateView && version == _logsBuildVersion) {
                    loading.IsVisible = false;
                    rows.IsVisible = true;
                }
            }
        }));
        refresh.HorizontalOptions = LayoutOptions.Start;
        refresh.VerticalOptions = LayoutOptions.Center;
        LogsSection.Children.Add(new AdaptiveColumns(300, 2, 420, heading, refresh));

        var logs = _model.Logs;
        var applications = logs.Select(log => log.Application).Concat(new[] { "Web", "Worker", "MAUI" }).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        var categories = logs.Select(log => log.Category).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        var levels = logs.Select(log => log.Level).Concat(new[] { "Information", "Warning", "Error", "Debug" }).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (!applications.Contains(_logApplication)) { _logApplication = null; }
        if (!categories.Contains(_logCategory)) { _logCategory = null; }
        if (!levels.Contains(_logLevel)) { _logLevel = null; }

        var count = TextLabel(string.Empty, color: Color.FromArgb("#666666"));
        var application = FilterPicker("DebugLogApplication", applications, _logApplication, value => $"{value} ({logs.Count(log => log.Application == value)})", value => { if (CanRender()) { _logApplication = value; Render(); } });
        var category = FilterPicker("DebugLogCategory", categories, _logCategory, value => $"{LogDisplayHelper.GetLogCategoryLabel(value, _localizer)} ({logs.Count(log => log.Category == value)})", value => { if (CanRender()) { _logCategory = value; Render(); } });
        var level = FilterPicker("Level", levels, _logLevel, value => $"{LogDisplayHelper.GetLogLevelLabel(value, _localizer)} ({logs.Count(log => log.Level == value)})", value => { if (CanRender()) { _logLevel = value; Render(); } });
        var search = new Entry { Text = _logSearch, Placeholder = T("DebugLogSearchPlaceholder") };
        var searchField = new VerticalStackLayout { Spacing = 4 };
        searchField.Children.Add(TextLabel(T("Search"), true));
        searchField.Children.Add(search);
        search.TextChanged += (_, e) => { if (CanRender()) { _logSearch = e.NewTextValue; Render(); } };
        LogsSection.Children.Add(new AdaptiveColumns(215, 4, 240, application, category, level, searchField));
        var exports = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center };
        Actions(exports, ButtonFor("DebugLogExportTxt", () => ExportLogsAsync(false)), ButtonFor("DebugLogExportJson", () => ExportLogsAsync(true)));
        LogsSection.Children.Add(new AdaptiveColumns(300, 2, 340, count, exports));
        LogsSection.Children.Add(loading);
        LogsSection.Children.Add(rows);

        bool CanRender() => CanUpdateView && version == _logsBuildVersion;

        void Render() {
            if (!CanRender()) { return; }
            var filtered = DebugLogService.FilterLogs(logs, _logApplication, _logCategory, _logLevel, _logSearch);
            count.Text = $"{T("DebugLogShowing")} {filtered.Count} {T("DebugLogOf")} {logs.Count} {T("DebugLogEntries")}";
            PagedRows(rows, filtered, RenderLog, emptyKey: "DebugLogNoEntries", fitSection: LogsSection, rowHeight: LogRowHeight);
        }
        Render();
    }

    private VerticalStackLayout FilterPicker(string key, string[] options, string? current, Func<string, string> label, Action<string?> update) {
        var field = new VerticalStackLayout { Spacing = 4 };
        field.Children.Add(TextLabel(T(key), true));
        var picker = new Picker { ItemsSource = new[] { $"{T("All")} ({_model.Logs.Count})" }.Concat(options.Select(label)).ToArray(), SelectedIndex = Array.IndexOf(options, current) + 1 };
        picker.SelectedIndexChanged += (_, _) => {
            if (!CanUpdateView || !picker.IsLoaded || picker.Handler == null || picker.SelectedIndex < 0) { return; }
            update(picker.SelectedIndex > 0 && picker.SelectedIndex <= options.Length ? options[picker.SelectedIndex - 1] : null);
        };
        field.Children.Add(picker);
        return field;
    }

    private View RenderLog(DebugLogEntry log) {
        var accent = Color.FromArgb(log.Level.ToLowerInvariant() switch { "warning" => "#FFC107", "error" or "fatal" => "#DC3545", "debug" or "verbose" => "#17A2B8", _ => "#6C757D" });
        var content = new VerticalStackLayout { Spacing = 0, BackgroundColor = Colors.White };
        var category = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        category.Children.Add(CompactText(LogDisplayHelper.GetLogCategoryLabel(log.Category, _localizer), bold: true));
        category.Children.Add(CompactText(log.Application, color: Color.FromArgb("#666666")));
        var details = new VerticalStackLayout { Spacing = 5, IsVisible = false, Padding = 12 };
        var button = new Button { Text = $"{T("SymbolTriangleRight")} {T("DebugLogDetails")}", FontAttributes = FontAttributes.Bold, BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = new Thickness(6), VerticalOptions = LayoutOptions.Center };
        button.Clicked += (_, _) => {
            if (!CanUpdateView) { return; }
            if (details.Children.Count == 0) {
                details.Children.Add(TextLabel(log.Message, true));
                if (log.DurationMs.HasValue) { details.Children.Add(TextLabel($"{T("DebugLogDuration")}: {log.DurationMs} ms")); }
                details.Children.Add(TextLabel($"{T("DebugLogApplication")}: {log.Application}"));
                details.Children.Add(TextLabel($"{T("Source")}: {log.SourceContext}"));
                if (log.Exception != null) {
                    details.Children.Add(TextLabel(T("DebugLogException"), true));
                    details.Children.Add(JsonEditor(log.Exception, 220));
                }
                if (log.Properties.Count > 0) { details.Children.Add(TextLabel(T("DebugLogProperties"), true)); }
                foreach (var item in log.Properties) { details.Children.Add(TextLabel($"{item.Key}: {item.Value}")); }
            }
            details.IsVisible = !details.IsVisible;
            button.Text = $"{T(details.IsVisible ? "SymbolTriangleDown" : "SymbolTriangleRight")} {T("DebugLogDetails")}";
        };

        var main = new Grid { ColumnSpacing = 12, Padding = new Thickness(12, 6), HeightRequest = LogRowHeight - 2 };
        View[] fields = [CompactText($"{log.Timestamp.ToLocalTime():dd-MM-yyyy HH:mm:ss}", 2), category,
            CompactText(LogDisplayHelper.GetLogLevelLabel(log.Level, _localizer), bold: true), CompactText(log.Message, 2), button];
        for (var index = 0; index < fields.Length; index++) {
            fields[index].VerticalOptions = LayoutOptions.Center;
            Grid.SetColumn((BindableObject)fields[index], index);
            main.Children.Add(fields[index]);
        }
        var widths = new[] { (155, 1.3), (150, 1.1), (105, .8) };
        foreach (var (_, weight) in widths) { main.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(weight, GridUnitType.Star))); }
        main.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(3, GridUnitType.Star)));
        main.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        var wide = false;
        void LayoutLog() {
            if (!CanUpdateView || !main.IsLoaded || main.Handler == null || main.Width <= 0) { return; }
            var next = main.Width >= 780;
            if (next == wide) { return; }
            wide = next;
            for (var index = 0; index < widths.Length; index++) {
                var (width, weight) = widths[index];
                main.ColumnDefinitions[index].Width = next ? new GridLength(width) : new GridLength(weight, GridUnitType.Star);
            }
        }
        main.SizeChanged += (_, _) => LayoutLog();
        main.Loaded += (_, _) => LayoutLog();
        content.Children.Add(main);
        content.Children.Add(details);

        var entry = new Grid { ColumnDefinitions = { new ColumnDefinition(new GridLength(5)), new ColumnDefinition(GridLength.Star) } };
        entry.Children.Add(new BoxView { Color = accent });
        Grid.SetColumn(content, 1);
        entry.Children.Add(content);
        return new Border { Style = (Style)Resources["DebugBlock"], Padding = 0, Content = entry };
    }

    private Task ExportLogsAsync(bool json) => RunAsync(async services => {
        var overview = services.GetRequiredService<DebugOverviewService>();
        var bytes = await Task.Run(() => {
            var logs = DebugLogService.FilterLogs(overview.LoadLogs(_logDirectory, 5000), _logApplication, _logCategory, _logLevel, _logSearch);
            return Encoding.UTF8.GetBytes(json ? DebugLogService.ExportJson(logs) : DebugLogService.ExportText(logs));
        });
        if (CanUpdateView && Window is { } window) {
            var fileName = $"testfusion-logs-{DateTime.Now:yyyyMMdd-HHmmss}.{(json ? "json" : "txt")}";
            await TestFusion.Maui.Platforms.Windows.DesktopFileSaver.SaveAsync(window, fileName, bytes);
        }
    }, "DebugExportFailed");
}
