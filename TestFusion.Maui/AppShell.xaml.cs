using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.Controls;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Views;

namespace TestFusion.Maui;

public partial class AppShell : Shell {
    private const string HomeRoute = "//home/overview";
    private const string SettingsRoute = "settings";
    private const string AnalysisRoute = "analysis";
    private const string DebugRoute = "debug";
    private readonly ILogger<AppShell> _logger;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly SemaphoreSlim _navigationGate = new(1, 1);
    private HomePage? _languageRestoreHome;

    static AppShell() {
        Routing.RegisterRoute(SettingsRoute, typeof(SettingsPage));
        Routing.RegisterRoute(AnalysisRoute, typeof(AnalysisPage));
        Routing.RegisterRoute(DebugRoute, typeof(DebugPage));
    }

    public AppShell(ILogger<AppShell> logger, IStringLocalizer<SharedResource> localizer) {
        _logger = logger;
        _localizer = localizer;
        InitializeComponent();
    }

    internal async Task ChangeLanguageAsync(string culture) {
        if (!DesktopLanguage.IsSupported(culture) || DesktopLanguage.Current == culture) { return; }

        await NavigateSafelyAsync(async () => {
            if (Window is not { } window || window.Page != this || Application.Current is not App app) { return; }

            var page = Navigation.ModalStack.LastOrDefault() ?? CurrentPage;
            if (page == null) { return; }

            var pages = Navigation.NavigationStack.Append(CurrentPage).Concat(Navigation.ModalStack).Append(page).OfType<Page>().Distinct().ToArray();
            if (pages.Any(IsPageBusy)) {
                await page.DisplayAlertAsync(_localizer["DesktopLanguage"], _localizer["DesktopLanguageBusy"], _localizer["ButtonCancel"]);
                return;
            }

            var hasWork = pages.Any(item => item is not HomePage || item.BindingContext is HomeViewModel { HasWorkingState: true });
            if (hasWork && !await page.DisplayAlertAsync(_localizer["DesktopLanguage"], _localizer["DesktopLanguageReloadConfirm"], _localizer["DesktopLanguageChange"], _localizer["ButtonCancel"])) { return; }

            if (pages.Any(IsPageBusy)) { return; }

            var navigation = CaptureLanguageNavigation(pages);
            try {
                var shell = app.ChangeLanguage(window, culture, navigation.LastOrDefault()?.Route);
                await shell.RestoreLanguageNavigationAsync(navigation);
            } catch (Exception exception) {
                _logger.LogError(exception, "Failed to change the desktop language");
                var currentShell = window.Page as AppShell ?? this;
                var currentPage = currentShell.Navigation.ModalStack.LastOrDefault() ?? currentShell.CurrentPage ?? page;
                await currentPage.DisplayAlertAsync(_localizer["DesktopLanguage"], _localizer["DesktopLanguageFailed"], _localizer["ButtonCancel"]);
            }
        });
    }

    private static IReadOnlyList<LanguageNavigationEntry> CaptureLanguageNavigation(IEnumerable<Page> pages) {
        var entries = new List<LanguageNavigationEntry>();
        foreach (var page in pages) {
            switch (page) {
                case AnalysisPage analysis when analysis.BindingContext is AnalysisViewModel model:
                    entries.Add(new(AnalysisRoute, model.SelectedIds.ToList()));
                    break;
                case SettingsPage:
                    entries.Add(new(SettingsRoute));
                    break;
                case DebugPage:
                    entries.Add(new(DebugRoute));
                    break;
            }
        }
        return entries;
    }

    internal void PrepareLanguageRestore(HomePage home, string route) {
        var (layout, titleKey) = route switch {
            SettingsRoute => (SkeletonLayout.Settings, "PageTitleSettings"),
            DebugRoute => (SkeletonLayout.Debug, "PageTitleDebug"),
            AnalysisRoute => (SkeletonLayout.Analysis, "InjectorComparison"),
            _ => (SkeletonLayout.Reports, "TestResultsOverview")
        };
        home.PrepareLanguageRestore(layout, _localizer[titleKey]);
        _languageRestoreHome = home;
        HomeContent.ContentTemplate = null;
        HomeContent.Content = home;
    }

    private Task RestoreLanguageNavigationAsync(IReadOnlyList<LanguageNavigationEntry> entries) {
        if (entries.Count == 0) { return Task.CompletedTask; }

        return NavigateAsync(async () => {
            try {
                await WaitForShellLoadedAsync();
                DesktopLanguage.ApplyCurrentCulture();

                foreach (var entry in entries) {
                    if (entry.SelectedIds != null) {
                        await GoToAsync(entry.Route, false, new ShellNavigationQueryParameters { ["SelectedIds"] = entry.SelectedIds });
                    } else if (entry.FocusCarbonX) {
                        await GoToAsync(entry.Route, false, new ShellNavigationQueryParameters { ["FocusCarbonX"] = true });
                    } else {
                        await GoToAsync(entry.Route, false);
                    }
                }
            } finally {
                var home = _languageRestoreHome;
                _languageRestoreHome = null;
                if (home != null) { await home.CompleteLanguageRestoreAsync(CurrentPage == home && Window?.Page == this); }
            }
        });
    }

    private async Task WaitForShellLoadedAsync() {
        var rootPage = CurrentPage;
        if (IsLoaded || rootPage?.IsLoaded == true) { return; }

        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnLoaded(object? sender, EventArgs e) => ready.TrySetResult();

        Loaded += OnLoaded;
        if (rootPage != null) { rootPage.Loaded += OnLoaded; }

        try {
            if (IsLoaded || rootPage?.IsLoaded == true) { return; }
            await ready.Task.WaitAsync(TimeSpan.FromSeconds(15));
        } finally {
            Loaded -= OnLoaded;
            if (rootPage != null) { rootPage.Loaded -= OnLoaded; }
        }
    }

    private sealed record LanguageNavigationEntry(string Route, List<string>? SelectedIds = null, bool FocusCarbonX = false);

    internal void PrepareCarbonXSetup(HomePage home) => PrepareLanguageRestore(home, SettingsRoute);

    internal Task OpenCarbonXSetupAsync() => RestoreLanguageNavigationAsync((LanguageNavigationEntry[])[new(SettingsRoute, FocusCarbonX: true)]);

    private static bool IsPageBusy(Page page) => page switch {
        SettingsPage settings => settings.IsProcessing,
        DebugPage debug => debug.IsProcessing,
        _ => page.BindingContext switch {
            HomeViewModel home => home.IsBusy,
            AnalysisViewModel analysis => analysis.IsBusy || analysis.IsExporting,
            _ => false
        }
    };

    internal Task OnAppNameClickedAsync() {
        return NavigateSafelyAsync(async () => {
            await CloseDebugIfOpenAsync();
            if (CurrentPage is not HomePage) {
                await GoToAsync(HomeRoute, false);
            }
        });
    }

    internal Task OpenSettingsAsync(bool focusCarbonX = false) {
        return NavigateSafelyAsync(async () => {
            await CloseDebugIfOpenAsync();
            if (CurrentPage is SettingsPage settings) {
                if (focusCarbonX) { settings.FocusCarbonX(); }
                return;
            }
            if (focusCarbonX) { await GoToAsync(SettingsRoute, false, new ShellNavigationQueryParameters { ["FocusCarbonX"] = true }); }
            else { await GoToAsync(SettingsRoute, false); }
        });
    }

    internal Task OpenAnalysisAsync(List<string> selectedIds) {
        return NavigateAsync(async () => {
            if (CurrentPage is HomePage && Navigation.ModalStack.Count == 0) {
                await GoToAsync(AnalysisRoute, false, new ShellNavigationQueryParameters { ["SelectedIds"] = selectedIds });
            }
        });
    }

    internal Task OpenDebugAnalysisAsync(Page page, string reportId) {
        return NavigateAsync(async () => {
            if (CurrentPage != page && Navigation.ModalStack.LastOrDefault() != page) { return; }
            await GoToAsync("..", false);
            await GoToAsync(AnalysisRoute, false, new ShellNavigationQueryParameters { ["SelectedIds"] = new List<string> { reportId } });
        });
    }

    internal Task GoBackAsync(Page page) {
        return NavigateSafelyAsync(async () => {
            if (Navigation.ModalStack.LastOrDefault() == page || (CurrentPage == page && Navigation.NavigationStack.Count > 1)) {
                await GoToAsync("..", false);
            }
        });
    }

    private Task OpenDebugAsync() {
        return NavigateSafelyAsync(async () => {
            if (CurrentPage is not DebugPage && Navigation.ModalStack.Count == 0) {
                await GoToAsync(DebugRoute, false);
            }
        });
    }

    private async Task CloseDebugIfOpenAsync() {
        if (Navigation.ModalStack.LastOrDefault() is DebugPage) {
            await GoToAsync("..", false);
        }
    }

    private async Task NavigateSafelyAsync(Func<Task> navigate) {
        try {
            await NavigateAsync(navigate);
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to navigate in the desktop application");
        }
    }

    private async Task NavigateAsync(Func<Task> navigate) {
        await _navigationGate.WaitAsync();
        try {
            DesktopLanguage.ApplyCurrentCulture();
            await navigate();
        } finally {
            _navigationGate.Release();
        }
    }
}
