using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using TestFusion.Core.Interfaces;
using TestFusion.Data.Repositories;
using TestFusion.Services.Models;
using TestFusion.Services.Services;

namespace TestFusion.Services.Extensions;

public static class ServiceCollectionExtensions {
    public static IServiceCollection AddTestFusionServices(this IServiceCollection services, IConfiguration configuration, string dataProtectionKeysPath) {
        services.AddDataProtection().SetApplicationName("TestFusion").PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath));
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        services.AddMemoryCache();
        services.Configure<LoggingSettings>(configuration.GetSection("LoggingSettings"));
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

    public static IServiceCollection AddTestFusionSynchronization(this IServiceCollection services, IConfiguration configuration) {
        services.Configure<SiteSettings>(configuration.GetSection("SiteSettings"));
        services.Configure<Intervals>(configuration.GetSection("Intervals"));
        services.AddSingleton<IPlaywright, PlaywrightService>();
        services.AddScoped<ISyncService, SyncService>();
        services.AddScoped<ReportJsonService>();
        services.AddScoped<DebugOverviewService>();
        return services;
    }
}
