using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Localization;
using Microsoft.Maui.LifecycleEvents;
using Microsoft.Maui.Storage;
using Serilog;
using Serilog.Formatting.Compact;
using TestFusion.Core.Interfaces;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Services.Services;
using TestFusion.Data.Extensions;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.Platforms.Windows;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Views;
using TestFusion.Services.Extensions;

namespace TestFusion.Maui;

public static class MauiProgram {
    public static MauiApp CreateMauiApp() {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        DesktopTextSelection.Register();

        builder.ConfigureLifecycleEvents(events => events.AddWindows(windows => windows.OnWindowCreated(DesktopWindowBehavior.Attach)));

        DesktopConfiguration.Load(builder.Configuration);

        var connectionString = builder.Configuration.GetConnectionString("PostGresConnection")
            ?? throw new InvalidOperationException("Connection string 'PostGresConnection' not found.");
        var dataProtectionKeysPath = DesktopConfiguration.GetDataProtectionKeysPath(builder.Configuration);
        var logDirectory = DesktopConfiguration.GetLogDirectory(builder.Configuration);
        Directory.CreateDirectory(logDirectory);
        var fileLogger = new LoggerConfiguration()
            .MinimumLevel.Debug()
            .Enrich.FromLogContext()
            .WriteTo.File(new CompactJsonFormatter(), Path.Combine(logDirectory, "maui-.jsonl"),
                rollingInterval: RollingInterval.Day, retainedFileCountLimit: null, flushToDiskInterval: TimeSpan.FromSeconds(1))
            .CreateLogger();
        builder.Logging.AddSerilog(fileLogger, dispose: true);

        builder.Services.AddTestFusionData(connectionString);
        builder.Services.AddTestFusionServices(builder.Configuration, dataProtectionKeysPath, useStandaloneDataProtection: true);
        builder.Services.AddSingleton<IStringLocalizer<SharedResource>>(services => new SelectedCultureStringLocalizer<SharedResource>(
            services.GetRequiredService<IStringLocalizerFactory>().Create(typeof(SharedResource)), () => DesktopLanguage.Culture));
        builder.Services.AddTestFusionSynchronization(builder.Configuration, Path.Combine(FileSystem.AppDataDirectory, "playwright-session"));

        builder.Services.AddSingleton(services => new LogRetentionService(
            services.GetRequiredService<IRuntimeSettingsReader>(), services.GetRequiredService<ILogger<LogRetentionService>>(), logDirectory, "maui-"));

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
