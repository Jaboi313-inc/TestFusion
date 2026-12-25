using TestFusion.Services.Extensions;
using TestFusion.Services.Configuration;
using TestFusion.Data.Extensions;
using TestFusion.Services.Services;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Hosting.WindowsServices;
using Serilog;
using Serilog.Formatting.Compact;
using TestFusion.Core.Interfaces;

var isWindowsService = OperatingSystem.IsWindows() && WindowsServiceHelpers.IsWindowsService();
var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings {
    Args = args,
    ContentRootPath = isWindowsService ? AppContext.BaseDirectory : null,
    EnvironmentName = isWindowsService ? Environments.Production : null
});

builder.Services.AddWindowsService(options => options.ServiceName = "TestFusionWorker");
if (isWindowsService) {
    if (builder.Configuration.GetValue<bool>(InstallationConfiguration.UseSharedConfigurationKey)) {
        InstallationConfiguration.Load(builder.Configuration, InstallationConfiguration.GetFilePath());
    }
    builder.Services.Configure<HostOptions>(options => options.ShutdownTimeout = TimeSpan.FromMinutes(2));
}

var storage = WorkerStoragePaths.Resolve(builder.Configuration, builder.Environment.ContentRootPath, isWindowsService);
var dataProtectionKeysPath = storage.DataProtectionKeysPath;
var logDirectory = storage.LogDirectory;

Directory.CreateDirectory(dataProtectionKeysPath);
Directory.CreateDirectory(logDirectory);
Directory.CreateDirectory(storage.SessionPath);

builder.Logging.ClearProviders();

if (!isWindowsService) {
    builder.Logging.AddSimpleConsole(options => {
        options.SingleLine = true;
        options.TimestampFormat = "dd-MM-yyyy HH:mm:ss ";
        options.UseUtcTimestamp = false;
        options.ColorBehavior = LoggerColorBehavior.Enabled;
    });
}

var fileLogger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .Enrich.FromLogContext()
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine(logDirectory, "worker-.jsonl"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: null,
        flushToDiskInterval: TimeSpan.FromSeconds(1))
    .CreateLogger();

builder.Logging.AddSerilog(fileLogger, dispose: true);

builder.Services.AddTestFusionServices(builder.Configuration, dataProtectionKeysPath);
builder.Services.AddTestFusionSynchronization(builder.Configuration, storage.SessionPath);
builder.Services.AddHostedService<LogRetentionService>(services => new LogRetentionService(
    services.GetRequiredService<IRuntimeSettingsReader>(), services.GetRequiredService<ILogger<LogRetentionService>>(), logDirectory, "worker-"));
builder.Services.AddHostedService<Worker>();
builder.Services.AddTestFusionData(builder.Configuration.GetConnectionString("PostGresConnection") ?? throw new InvalidOperationException("Connection string 'PostGresConnection' not found."));

var host = builder.Build();

host.Run();
