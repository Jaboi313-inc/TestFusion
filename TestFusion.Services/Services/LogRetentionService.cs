using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Services.Services;

public sealed class LogRetentionService(IRuntimeSettingsReader settingsReader, ILogger<LogRetentionService> logger, string logDirectory, string filePrefix) : BackgroundService {
    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        while (!stoppingToken.IsCancellationRequested) {
            try {
                var settings = (await settingsReader.GetAsync(stoppingToken)).Diagnostics;
                if (settings.RetentionDays is < 1 or > DiagnosticsSettings.MaximumRetentionDays) {
                    logger.LogWarning("Log retention cleanup skipped because the configured retention is invalid");
                }
                else {
                    var removedCount = LogFileMaintenance.Cleanup(logDirectory, settings.RetentionDays, filePrefix);
                    if (removedCount > 0) { logger.LogInformation("Log retention cleanup removed {RemovedCount} files older than {RetentionDays} days", removedCount, settings.RetentionDays); }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogWarning(ex, "Log retention cleanup skipped"); }

            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        }
    }
}
