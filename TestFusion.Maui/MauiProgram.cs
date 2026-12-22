using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Storage;
using TestFusion.Data.Extensions;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Views;
using TestFusion.Services.Extensions;

namespace TestFusion.Maui;

public static class MauiProgram {
    public static MauiApp CreateMauiApp() {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();

        builder.ConfigureLifecycleEvents(events => events.AddWindows(windows => windows.OnWindowCreated(window => {
            window.SystemBackdrop = null;
            if (Microsoft.UI.Windowing.AppWindowTitleBar.IsCustomizationSupported()) {
                var titleBar = window.AppWindow.TitleBar;
                titleBar.ButtonForegroundColor = Microsoft.UI.Colors.Black;
                titleBar.ButtonInactiveForegroundColor = Microsoft.UI.Colors.Gray;
            }
        })));

        DesktopConfiguration.Load(builder.Configuration);

        var connectionString = builder.Configuration.GetConnectionString("PostGresConnection")
            ?? throw new InvalidOperationException("Connection string 'PostGresConnection' not found.");
        var dataProtectionKeysPath = DesktopConfiguration.GetDataProtectionKeysPath(builder.Configuration);

        builder.Services.AddTestFusionData(connectionString);
        builder.Services.AddTestFusionServices(builder.Configuration, dataProtectionKeysPath, useStandaloneDataProtection: true);
        builder.Services.AddTestFusionSynchronization(builder.Configuration, Path.Combine(FileSystem.AppDataDirectory, "playwright-session"));

        builder.Services.AddTransient<AppShell>();
        builder.Services.AddTransient<HomeViewModel>();
        builder.Services.AddTransient<AnalysisViewModel>();
        builder.Services.AddTransient<SettingsEditorViewModel>();
        builder.Services.AddTransient<HomePage>();
        builder.Services.AddTransient<AnalysisPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<DebugPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
