using System.Diagnostics;
using Microsoft.Extensions.Logging;
using TestFusion.Maui.Views;

namespace TestFusion.Maui;

public partial class AppShell : Shell {
    private const string HomeRoute = "//home/overview";
    private const string SettingsRoute = "settings";
    private const string AnalysisRoute = "analysis";
    private const string DebugRoute = "debug";
    private const int DebugClickCount = 5;
    private static readonly TimeSpan DebugClickWindow = TimeSpan.FromSeconds(4);
    private readonly ILogger<AppShell> _logger;
    private readonly Stopwatch _debugClickTimer = new();
    private readonly SemaphoreSlim _navigationGate = new(1, 1);
    private int _debugClicks;

    public AppShell(ILogger<AppShell> logger) {
        _logger = logger;
        InitializeComponent();

        Routing.RegisterRoute(SettingsRoute, typeof(SettingsPage));
        Routing.RegisterRoute(AnalysisRoute, typeof(AnalysisPage));
        Routing.RegisterRoute(DebugRoute, typeof(DebugPage));
    }

    internal Task OnAppNameClickedAsync() {
        if (!_debugClickTimer.IsRunning || _debugClickTimer.Elapsed > DebugClickWindow) {
            _debugClicks = 0;
            _debugClickTimer.Restart();
        }

        if (++_debugClicks >= DebugClickCount) {
            return OpenDebugAsync();
        }

        return NavigateSafelyAsync(async () => {
            await CloseDebugIfOpenAsync();
            if (CurrentPage is not HomePage) {
                await GoToAsync(HomeRoute, false);
            }
        });
    }

    internal Task OpenSettingsAsync() {
        ResetDebugClicks();
        return NavigateSafelyAsync(async () => {
            await CloseDebugIfOpenAsync();
            if (CurrentPage is not SettingsPage) {
                await GoToAsync(SettingsRoute, false);
            }
        });
    }

    internal Task OpenAnalysisAsync(List<string> selectedIds) {
        ResetDebugClicks();
        return NavigateAsync(async () => {
            if (CurrentPage is HomePage && Navigation.ModalStack.Count == 0) {
                await GoToAsync(AnalysisRoute, false, new ShellNavigationQueryParameters { ["SelectedIds"] = selectedIds });
            }
        });
    }

    internal Task GoBackAsync(Page page) {
        ResetDebugClicks();
        return NavigateSafelyAsync(async () => {
            if (Navigation.ModalStack.LastOrDefault() == page || (CurrentPage == page && Navigation.NavigationStack.Count > 1)) {
                await GoToAsync("..", false);
            }
        });
    }

    private Task OpenDebugAsync() {
        ResetDebugClicks();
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

    private void ResetDebugClicks() {
        _debugClicks = 0;
        _debugClickTimer.Reset();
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
