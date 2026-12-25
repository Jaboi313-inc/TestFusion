using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.Controls.Shapes;
using TestFusion.Maui.Controls;
using TestFusion.Core;
using TestFusion.Core.Models;
using TestFusion.Core.Models.ViewModels;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.Platforms.Windows;
using TestFusion.Services.Services;

namespace TestFusion.Maui.Views;

public partial class DebugPage : ContentPage {
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<DebugPage> _logger;
    private readonly string _logDirectory;
    private DebugViewModel _model = new();
    private bool _busy;
    private bool _loaded;
    private readonly Button _retryLoad;
    private readonly Dictionary<VerticalStackLayout, Action> _resizePagedSections = [];
    private readonly Dictionary<VerticalStackLayout, int> _pagedSectionSizes = [];
    private bool _resizePagesQueued;
    private static readonly Color Success = Color.FromArgb("#087C3D");
    private static readonly Color Error = Color.FromArgb("#B42318");
    private static readonly Color Warning = Color.FromArgb("#8A5800");

    internal bool IsProcessing => _busy;

    public DebugPage(IStringLocalizer<SharedResource> localizer, IServiceScopeFactory scopeFactory, ILogger<DebugPage> logger, IConfiguration configuration) {
        _localizer = localizer;
        _scopeFactory = scopeFactory;
        _logger = logger;
        _logDirectory = DesktopConfiguration.GetLogDirectory(configuration);
        InitializeComponent();
        DebugScroll.SizeChanged += (_, _) => QueueResizePagedSections();
        DatabaseSection.SizeChanged += (_, _) => QueueResizePagedSections();
        LogsSection.SizeChanged += (_, _) => QueueResizePagedSections();

        Title = T("PageTitleDebug");
        Heading.Text = Title;
        BackButton.Text = T("ButtonBack");
        SemanticProperties.SetDescription(LoadingSkeleton, T("Loading"));
        AddNavigation("Settings", SettingsSection);
        AddNavigation("DebugJsonViewer", JsonSection);
        AddNavigation("DebugFakeReports", FakeSection);
        AddNavigation("DebugUniqueTests", TestsSection);
        AddNavigation("DebugDatabase", DatabaseSection);
        AddNavigation("Logs", LogsSection);
        _retryLoad = ButtonFor("ButtonRefresh", LoadAsync);
        _retryLoad.Margin = new Thickness(0, 0, 6, 6);
        QuickNavigation.Children.Add(_retryLoad);
    }

    protected override async void OnAppearing() {
        base.OnAppearing();
        if (!_loaded) { await LoadAsync(); }
    }

    private Task LoadAsync() => RunAsync(async services => {
        var overview = services.GetRequiredService<DebugOverviewService>();
        _model = await Task.Run(() => overview.GetOverviewAsync(logDirectory: _logDirectory));
        _selectedIds.Clear();
        BuildSettings();
        BuildJsonViewer();
        BuildFakeReports();
        BuildTests();
        BuildDatabase();
        BuildLogs();
        _loaded = true;
        _retryLoad.IsVisible = false;
        DebugContent.IsVisible = true;
    }, "DebugLoadFailed");

    private async Task RunAsync(Func<IServiceProvider, Task> action, string errorKey = "DebugActionFailed") {
        if (_busy) { return; }
        _busy = true;
        LoadingSkeleton.IsVisible = !_loaded;
        BusyIndicator.IsRunning = BusyIndicator.IsVisible = _loaded;
        DebugContent.IsEnabled = false;
        QuickNavigation.IsEnabled = false;
        BackButton.IsEnabled = false;
        SetMessage(string.Empty);
        try {
            await using var scope = _scopeFactory.CreateAsyncScope();
            await action(scope.ServiceProvider);
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to process desktop debug operation {Operation}", errorKey);
            SetMessage(T(errorKey), true);
        } finally {
            _busy = false;
            LoadingSkeleton.IsVisible = false;
            BusyIndicator.IsRunning = BusyIndicator.IsVisible = false;
            DebugContent.IsEnabled = true;
            QuickNavigation.IsEnabled = true;
            BackButton.IsEnabled = true;
        }
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (!_busy && Shell.Current is AppShell shell) { await shell.GoBackAsync(this); }
    }

    private void AddNavigation(string key, VisualElement target) {
        var button = ButtonFor(key, () => DebugScroll.ScrollToAsync(target.Parent is VisualElement border ? border : target, ScrollToPosition.Start, true));
        button.Margin = new Thickness(0, 0, 6, 6);
        QuickNavigation.Children.Add(button);
    }

    private string T(string key, params object[] args) => args.Length == 0 ? _localizer[key].Value : _localizer[key, args].Value;
    private string Sentence(string key, params object[] args) => T(key, args) + T("SymbolDot");

    private void SetMessage(string text, bool error = false) {
        Message.Text = text;
        Message.TextColor = error ? Error : Success;
        Message.IsVisible = text.Length > 0;
    }

    private static Label TextLabel(string text, bool bold = false, Color? color = null) {
        var label = new Label { Text = text, LineBreakMode = LineBreakMode.WordWrap, FontAttributes = bold ? FontAttributes.Bold : FontAttributes.None, VerticalOptions = LayoutOptions.Center };
        if (color != null) { label.TextColor = color; }
        return label;
    }

    private static Label CompactText(string text, int maxLines = 1, bool bold = false, Color? color = null) {
        var label = TextLabel(text, bold, color);
        label.MaxLines = maxLines;
        label.LineBreakMode = LineBreakMode.TailTruncation;
        ToolTipProperties.SetText(label, text);
        return label;
    }

    private void HeadingFor(VerticalStackLayout parent, string key, string? descriptionKey = null, int size = 20) {
        parent.Children.Add(new Label { Text = T(key), FontAttributes = FontAttributes.Bold, FontSize = size });
        if (descriptionKey != null) { parent.Children.Add(TextLabel(Sentence(descriptionKey), color: Color.FromArgb("#666666"))); }
    }

    private VerticalStackLayout Block(VerticalStackLayout parent) {
        var content = new VerticalStackLayout { Spacing = 8 };
        parent.Children.Add(new Border { Style = (Style)Resources["DebugBlock"], Content = content });
        return content;
    }

    private Button ButtonFor(string key, Func<Task> click, string? style = null) {
        var button = new Button { Text = T(key) };
        if (style != null) { button.Style = (Style)Application.Current!.Resources[style]; }
        button.Clicked += async (_, _) => await click();
        return button;
    }

    private static FlexLayout Actions(VerticalStackLayout parent, params Button[] buttons) {
        var row = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, AlignItems = Microsoft.Maui.Layouts.FlexAlignItems.Center };
        foreach (var button in buttons) {
            button.Margin = new Thickness(0, 0, 6, 6);
            row.Children.Add(button);
        }
        parent.Children.Add(row);
        return row;
    }

    private Task ExportAsync(string fileName, Func<byte[]> data) => RunAsync(async _ => {
        var bytes = await Task.Run(data);
        if (Window is { } window) { await DesktopFileSaver.SaveAsync(window, fileName, bytes); }
    }, "DebugExportFailed");

    private static Grid TableRow(double[] widths, params View[] cells) {
        var row = new Grid { ColumnSpacing = 1, BackgroundColor = Color.FromArgb("#DDDDDD") };
        for (var i = 0; i < widths.Length; i++) {
            row.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(widths[i], GridUnitType.Star)));
            var cell = new Border {
                StrokeThickness = 0, Padding = cells[i] is CheckBox or Button ? new Thickness(3, 6) : new Thickness(9, 8),
                BackgroundColor = Colors.Transparent, Content = cells[i]
            };
            if (cells[i] is Label label) { label.FontSize = 13; label.VerticalOptions = LayoutOptions.Start; }
            Grid.SetColumn(cell, i);
            row.Children.Add(cell);
        }
        return row;
    }

    private static void ColorTableRow(View view, Color background) {
        if (view is not Grid row) { return; }
        foreach (var cell in row.Children.OfType<Border>()) {
            cell.BackgroundColor = background;
        }
    }

    private static Label TableStatus(string text, Color foreground, Color background) {
        return new Label { Text = text, TextColor = foreground, BackgroundColor = background,
            FontSize = 13, FontAttributes = FontAttributes.Bold, Padding = new Thickness(6, 4), LineBreakMode = LineBreakMode.WordWrap };
    }

    private static Border StatusMessage(string text, Color foreground, string background, string stroke) {
        return new Border {
            Stroke = new SolidColorBrush(Color.FromArgb(stroke)), StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) },
            Padding = new Thickness(10, 8), BackgroundColor = Color.FromArgb(background), Content = TextLabel(text, true, foreground)
        };
    }

    private void PagedRows<TItem>(VerticalStackLayout parent, IReadOnlyList<TItem> rows, Func<TItem, View> render, int pageSize = 15, View? header = null, string emptyKey = "DebugTestsNoMatching", Action? pageChanging = null, VerticalStackLayout? fitSection = null, double rowHeight = 0) {
        if (fitSection != null) { _resizePagedSections.Remove(fitSection); }
        parent.Children.Clear();
        if (rows.Count == 0) {
            parent.Children.Add(TextLabel(Sentence(emptyKey)));
            return;
        }

        var page = 0;
        var visiblePageSize = fitSection == null ? pageSize : Math.Min(rows.Count, _pagedSectionSizes.GetValueOrDefault(fitSection, 1));
        var table = header != null;
        var list = new VerticalStackLayout { Spacing = table ? 1 : 8, BackgroundColor = table ? Color.FromArgb("#DDDDDD") : Colors.Transparent };
        if (fitSection != null && rowHeight > 0) { list.MinimumHeightRequest = visiblePageSize * rowHeight + (visiblePageSize - 1) * list.Spacing; }
        var previous = new Button { Text = T("SymbolArrowLeft"), WidthRequest = 44 };
        var next = new Button { Text = "→", WidthRequest = 44 };
        var count = TextLabel(string.Empty);
        var navigation = new HorizontalStackLayout { Spacing = 8, HorizontalOptions = LayoutOptions.End };
        navigation.Children.Add(previous);
        navigation.Children.Add(count);
        navigation.Children.Add(next);
        parent.Children.Add(navigation);
        var body = new VerticalStackLayout { Spacing = 1, BackgroundColor = table ? Color.FromArgb("#DDDDDD") : Colors.Transparent };
        if (header != null) {
            ColorTableRow(header, Color.FromArgb("#EEEEEE"));
            body.Children.Add(header);
        }
        body.Children.Add(list);
        if (table) {
            parent.Children.Add(new Border { Stroke = new SolidColorBrush(Color.FromArgb("#D8D8D8")), StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) }, Content = body });
        } else { parent.Children.Add(body); }

        void Render() {
            pageChanging?.Invoke();
            list.Children.Clear();
            var start = page * visiblePageSize;
            var rowIndex = 0;
            foreach (var item in rows.Skip(start).Take(visiblePageSize)) {
                var view = render(item);
                if (table) {
                    var color = Color.FromArgb(rowIndex++ % 2 == 0 ? "#FFFFFF" : "#F8F8F8");
                    ColorTableRow(view, color);
                    if (view is VerticalStackLayout stack && stack.Children.FirstOrDefault() is View first) { ColorTableRow(first, color); }
                }
                list.Children.Add(view);
            }
            count.Text = $"{start + 1}–{Math.Min(start + visiblePageSize, rows.Count)} / {rows.Count}";
            previous.IsEnabled = page > 0;
            next.IsEnabled = start + visiblePageSize < rows.Count;
        }

        previous.Clicked += (_, _) => { if (page > 0) { page--; Render(); } };
        next.Clicked += (_, _) => { if ((page + 1) * visiblePageSize < rows.Count) { page++; Render(); } };
        Render();

        if (fitSection != null && rowHeight > 0) {
            _resizePagedSections[fitSection] = () => {
                if (fitSection.Parent is not VisualElement card || DebugScroll.Height <= 0 || card.Height <= 0 || list.Height <= 0) { return; }
                var overhead = card.Height - list.Height;
                if (!double.IsFinite(overhead) || overhead < 0) { return; }
                var availableHeight = DebugScroll.Height - overhead - 12;
                var capacity = Math.Max(1, (int)Math.Floor((availableHeight + list.Spacing) / (rowHeight + list.Spacing)));
                _pagedSectionSizes[fitSection] = capacity;
                var size = Math.Min(capacity, rows.Count);
                if (size == visiblePageSize) { return; }
                var start = page * visiblePageSize;
                visiblePageSize = size;
                page = start / size;
                list.MinimumHeightRequest = size * rowHeight + (size - 1) * list.Spacing;
                Render();
            };
            QueueResizePagedSections();
        }
    }

    private void QueueResizePagedSections() {
        if (_resizePagesQueued || _resizePagedSections.Count == 0) { return; }
        _resizePagesQueued = true;
        Dispatcher.Dispatch(() => {
            _resizePagesQueued = false;
            foreach (var resize in _resizePagedSections.Values.ToArray()) { resize(); }
        });
    }

    private static Editor JsonEditor(string text, double height = 420) => new() {
        Text = text, IsReadOnly = true, FontFamily = "Consolas", FontSize = 12, HeightRequest = height,
        BackgroundColor = Color.FromArgb("#1E1E1E"), TextColor = Colors.White
    };
}
