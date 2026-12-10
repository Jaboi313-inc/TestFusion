using TestFusion.Services.Extensions;
using TestFusion.Data.Extensions;
using TestFusion.Services.Services;
using Microsoft.Extensions.Logging.Console;
using Serilog;
using Serilog.Formatting.Compact;
using TestFusion.Services.Models;

var builder = Host.CreateApplicationBuilder(args);

var dataProtectionKeysPath = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, "..", "DataProtectionKeys"));

Directory.CreateDirectory(dataProtectionKeysPath);

builder.Logging.ClearProviders();

builder.Logging.AddSimpleConsole(options =>
{
    options.SingleLine = true;
    options.TimestampFormat = "dd-MM-yyyy HH:mm:ss ";
    options.UseUtcTimestamp = false;
    options.ColorBehavior = LoggerColorBehavior.Enabled;
});

var logDirectory = Path.GetFullPath(
    Path.Combine(builder.Environment.ContentRootPath, "..", "logs"));

Directory.CreateDirectory(logDirectory);

var loggingSettings = builder.Configuration.GetSection("LoggingSettings").Get<LoggingSettings>() ?? new LoggingSettings();
var removedLogFiles = LogFileMaintenance.Cleanup(logDirectory, loggingSettings.RetentionDays);

var fileLogger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .Enrich.FromLogContext()
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine(logDirectory, "worker-.jsonl"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: Math.Max(loggingSettings.RetentionDays, 1),
        flushToDiskInterval: TimeSpan.FromSeconds(1))
    .CreateLogger();

builder.Logging.AddSerilog(fileLogger, dispose: true);

builder.Services.AddTestFusionServices(builder.Configuration, dataProtectionKeysPath);
builder.Services.AddTestFusionSynchronization(builder.Configuration);
builder.Services.AddHostedService<Worker>();
builder.Services.AddTestFusionData(builder.Configuration.GetConnectionString("PostGresConnection") ?? throw new InvalidOperationException("Connection string 'PostGresConnection' not found."));

var host = builder.Build();

if (removedLogFiles > 0) {
    host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("LogRetention").LogInformation("Log retention cleanup removed {RemovedCount} files older than {RetentionDays} days", removedLogFiles, loggingSettings.RetentionDays);
}

host.Run();
