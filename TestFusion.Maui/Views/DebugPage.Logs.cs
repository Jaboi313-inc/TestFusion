using System.Text;
using Microsoft.Extensions.DependencyInjection;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;
using TestFusion.Maui.Controls;
using TestFusion.Services.Services;

namespace TestFusion.Maui.Views;

public partial class DebugPage {
    private string? _logApplication;
    private string? _logCategory;
    private string? _logLevel;
    private string? _logSearch;

    private void BuildLogs() {
        LogsSection.Children.Clear();
        var heading = new VerticalStackLayout { Spacing = 4 };
        HeadingFor(heading, "Logs", "DebugLogsDescription");
        var refresh = ButtonFor("ButtonRefresh", () => RunAsync(async services => {
            var overview = services.GetRequiredService<DebugOverviewService>();
            _model.Logs = await Task.Run(() => overview.LoadLogs(_logDirectory, 500));
            BuildLogs();
        }));
        refresh.HorizontalOptions = LayoutOptions.End;
        refresh.VerticalOptions = LayoutOptions.Center;
        LogsSection.Children.Add(new AdaptiveColumns(300, 2, heading, refresh));

        var logs = _model.Logs;
        var applications = logs.Select(log => log.Application).Concat(["Web", "Worker", "MAUI"]).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        var categories = logs.Select(log => log.Category).Distinct(StringComparer.OrdinalIgnoreCase).Order().ToArray();
        var levels = logs.Select(log => log.Level).Concat(["Information", "Warning", "Error", "Debug"]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (!applications.Contains(_logApplication)) { _logApplication = null; }
        if (!categories.Contains(_logCategory)) { _logCategory = null; }
        if (!levels.Contains(_logLevel)) { _logLevel = null; }

        var rows = new VerticalStackLayout { Spacing = 6 };
        var count = TextLabel(string.Empty, color: Color.FromArgb("#666666"));
        var application = FilterPicker("DebugLogApplication", applications, _logApplication, value => $"{value} ({logs.Count(log => log.Application == value)})", value => { _logApplication = value; Render(); });
        var category = FilterPicker("DebugLogCategory", categories, _logCategory, value => $"{LogDisplayHelper.GetLogCategoryLabel(value, _localizer)} ({logs.Count(log => log.Category == value)})", value => { _logCategory = value; Render(); });
        var level = FilterPicker("Level", levels, _logLevel, value => $"{LogDisplayHelper.GetLogLevelLabel(value, _localizer)} ({logs.Count(log => log.Level == value)})", value => { _logLevel = value; Render(); });
        var search = new Entry { Text = _logSearch, Placeholder = T("DebugLogSearchPlaceholder") };
        var searchField = new VerticalStackLayout { Spacing = 4 };
        searchField.Children.Add(TextLabel(T("Search"), true));
        searchField.Children.Add(search);
        search.TextChanged += (_, e) => { _logSearch = e.NewTextValue; Render(); };
        LogsSection.Children.Add(new AdaptiveColumns(215, 4, application, category, level, searchField));
        var exports = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center };
        var actions = Actions(exports, ButtonFor("DebugLogExportTxt", () => ExportLogsAsync(false)), ButtonFor("DebugLogExportJson", () => ExportLogsAsync(true)));
        actions.JustifyContent = Microsoft.Maui.Layouts.FlexJustify.End;
        LogsSection.Children.Add(new AdaptiveColumns(300, 2, count, exports));
        LogsSection.Children.Add(rows);

        void Render() {
            var filtered = DebugLogService.FilterLogs(logs, _logApplication, _logCategory, _logLevel, _logSearch);
            count.Text = $"{T("DebugLogShowing")} {filtered.Count} {T("DebugLogOf")} {logs.Count} {T("DebugLogEntries")}";
            PagedRows(rows, filtered, RenderLog, pageSize: 20, emptyKey: "DebugLogNoEntries");
        }
        Render();
    }

    private VerticalStackLayout FilterPicker(string key, string[] options, string? current, Func<string, string> label, Action<string?> update) {
        var field = new VerticalStackLayout { Spacing = 4 };
        field.Children.Add(TextLabel(T(key), true));
        var picker = new Picker { ItemsSource = new[] { $"{T("All")} ({_model.Logs.Count})" }.Concat(options.Select(label)).ToArray(), SelectedIndex = Array.IndexOf(options, current) + 1 };
        picker.SelectedIndexChanged += (_, _) => update(picker.SelectedIndex > 0 && picker.SelectedIndex <= options.Length ? options[picker.SelectedIndex - 1] : null);
        field.Children.Add(picker);
        return field;
    }

    private View RenderLog(DebugLogEntry log) {
        var accent = Color.FromArgb(log.Level.ToLowerInvariant() switch { "warning" => "#FFC107", "error" or "fatal" => "#DC3545", "debug" or "verbose" => "#17A2B8", _ => "#6C757D" });
        var content = new VerticalStackLayout { Spacing = 0, BackgroundColor = Colors.White };
        var category = new VerticalStackLayout { Spacing = 3 };
        category.Children.Add(TextLabel(LogDisplayHelper.GetLogCategoryLabel(log.Category, _localizer), true));
        category.Children.Add(TextLabel(log.Application, color: Color.FromArgb("#666666")));
        var main = new Grid {
            ColumnDefinitions = { new ColumnDefinition(new GridLength(1.1, GridUnitType.Star)), new ColumnDefinition(new GridLength(1.0, GridUnitType.Star)), new ColumnDefinition(new GridLength(.8, GridUnitType.Star)), new ColumnDefinition(new GridLength(3, GridUnitType.Star)) },
            ColumnSpacing = 14, Padding = new Thickness(12, 10)
        };
        View[] fields = [TextLabel($"{log.Timestamp.ToLocalTime():dd-MM-yyyy HH:mm:ss}"), category,
            TextLabel(LogDisplayHelper.GetLogLevelLabel(log.Level, _localizer), true), TextLabel(log.Message)];
        for (var index = 0; index < fields.Length; index++) {
            fields[index].VerticalOptions = LayoutOptions.Start;
            Grid.SetColumn(fields[index], index);
            main.Children.Add(fields[index]);
        }
        content.Children.Add(main);
        var details = new VerticalStackLayout { Spacing = 5, IsVisible = false, Padding = 12 };
        var button = new Button { Text = $"{T("SymbolTriangleRight")} {T("DebugLogDetails")}", HorizontalOptions = LayoutOptions.Start, FontAttributes = FontAttributes.Bold, BackgroundColor = Colors.Transparent, BorderWidth = 0, Padding = new Thickness(12, 6) };
        button.Clicked += (_, _) => {
            if (details.Children.Count == 0) {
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
        content.Children.Add(new BoxView { HeightRequest = 1, Color = Color.FromArgb("#E1E1E1") });
        var summary = new Grid { BackgroundColor = Color.FromArgb("#F4F4F4") };
        summary.Children.Add(button);
        content.Children.Add(summary);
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
        if (Window is { } window) {
            var fileName = $"testfusion-logs-{DateTime.Now:yyyyMMdd-HHmmss}.{(json ? "json" : "txt")}";
            await TestFusion.Maui.Platforms.Windows.DesktopFileSaver.SaveAsync(window, fileName, bytes);
        }
    }, "DebugExportFailed");
}
