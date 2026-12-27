using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TestFusion.Core.Interfaces;
using TestFusion.Data.Repositories;
using TestFusion.Services.Models;
using TestFusion.Services.Services;

namespace TestFusion.Services.Extensions;

public static class ServiceCollectionExtensions {
    public static IServiceCollection AddTestFusionServices(this IServiceCollection services, IConfiguration configuration, string dataProtectionKeysPath, bool useStandaloneDataProtection = false) {
        const string applicationName = "TestFusion";
        var keysDirectory = new DirectoryInfo(dataProtectionKeysPath);

        if (useStandaloneDataProtection) {
            services.AddSingleton<IDataProtectionProvider>(_ => DataProtectionProvider.Create(keysDirectory, builder => builder.SetApplicationName(applicationName)));
        } else {
            services.AddDataProtection().SetApplicationName(applicationName).PersistKeysToFileSystem(keysDirectory);
        }

        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.AddMemoryCache();
        services.AddSingleton<IRuntimeSettingsReader, RuntimeSettingsReader>();
        services.AddSingleton<ISynchronizationStatusService, SynchronizationStatusService>();
        services.AddSingleton<IDatabaseConnectionCheck, DatabaseConnectionCheck>();
        services.AddScoped<ISecretProtector, SecretProtector>();
        services.AddScoped<ISettingsService, SettingsService>();
        services.AddSingleton<ITimeZoneService, TimeZoneService>();
        services.AddSingleton<JSONService>();
        services.AddScoped<ITestReportRepository, TestReportRepository>();
        services.AddSingleton<ITemporaryReportStore, TemporaryReportStore>();
        services.AddScoped<TestReportService>();
        services.AddScoped<AnalysisWorkflowService>();
        return services;
    }

    public static IServiceCollection AddTestFusionSynchronization(this IServiceCollection services, IConfiguration configuration, string? sessionPath = null) {
        services.Configure<SiteSettings>(configuration.GetSection("SiteSettings"));
        if (sessionPath != null) {
            services.PostConfigure<SiteSettings>(settings => settings.SessionPath = sessionPath);
        }
        services.AddSingleton<IPlaywright, PlaywrightService>();
        services.AddScoped<ISyncService, SyncService>();
        services.AddScoped<ReportJsonService>();
        services.AddScoped<DebugOverviewService>();
        return services;
    }
}
