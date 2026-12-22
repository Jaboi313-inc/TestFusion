using Microsoft.Extensions.Logging;
using TestFusion.Maui.Views;

namespace TestFusion.Maui;

public partial class AppShell : Shell {
    private const string HomeRoute = "//home/overview";
    private const string SettingsRoute = "settings";
    private const string AnalysisRoute = "analysis";
    private const string DebugRoute = "debug";
    private readonly ILogger<AppShell> _logger;
    private readonly SemaphoreSlim _navigationGate = new(1, 1);

    public AppShell(ILogger<AppShell> logger) {
        _logger = logger;
        InitializeComponent();

        Routing.RegisterRoute(SettingsRoute, typeof(SettingsPage));
        Routing.RegisterRoute(AnalysisRoute, typeof(AnalysisPage));
        Routing.RegisterRoute(DebugRoute, typeof(DebugPage));
    }

    internal Task OnAppNameClickedAsync() {
        return NavigateSafelyAsync(async () => {
            await CloseDebugIfOpenAsync();
            if (CurrentPage is not HomePage) {
                await GoToAsync(HomeRoute, false);
            }
        });
    }

    internal Task OpenSettingsAsync() {
        return NavigateSafelyAsync(async () => {
            await CloseDebugIfOpenAsync();
            if (CurrentPage is not SettingsPage) {
                await GoToAsync(SettingsRoute, false);
            }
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
            await navigate();
        } finally {
            _navigationGate.Release();
        }
    }
}
