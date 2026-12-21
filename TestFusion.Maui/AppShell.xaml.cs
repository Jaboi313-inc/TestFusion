using System.Diagnostics;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Maui.Views;

namespace TestFusion.Maui;

public partial class AppShell : Shell {
    private const string DebugRoute = "debug";
    private const int DebugClickCount = 5;
    private static readonly TimeSpan DebugClickWindow = TimeSpan.FromSeconds(4);
    private readonly Stopwatch _debugClickTimer = new();
    private int _debugClicks;
    private bool _openingDebug;

    public AppShell(IStringLocalizer<SharedResource> localizer) {
        InitializeComponent();

        Routing.RegisterRoute(DebugRoute, typeof(DebugPage));

        AppNameButton.Text = localizer["AppName"];
        SetItemTitle(HomeItem, HomeContent, localizer["SettingsInjectorOverview"]);
        SetItemTitle(AnalysisItem, AnalysisContent, localizer["SettingsSectionAnalysis"]);
        SetItemTitle(SettingsItem, SettingsContent, localizer["PageTitleSettings"]);
    }

    private async void OnAppNameClicked(object? sender, EventArgs e) {
        if (!_debugClickTimer.IsRunning || _debugClickTimer.Elapsed > DebugClickWindow) {
            _debugClicks = 0;
            _debugClickTimer.Restart();
        }

        if (++_debugClicks >= DebugClickCount) {
            await OpenDebugAsync();
        }
    }

    private async Task OpenDebugAsync() {
        _debugClicks = 0;
        _debugClickTimer.Reset();

        if (_openingDebug || CurrentPage is DebugPage || Navigation.ModalStack.Count > 0) {
            return;
        }

        _openingDebug = true;
        try {
            await GoToAsync(DebugRoute);
        } finally {
            _openingDebug = false;
        }
    }

    private static void SetItemTitle(FlyoutItem item, ShellContent content, string title) {
        item.Title = title;
        content.Title = title;
    }
}
