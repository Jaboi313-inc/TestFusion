using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

public class Worker(ILogger<Worker> logger, IRuntimeSettingsReader settingsReader, IServiceScopeFactory scopeFactory, TimeProvider? clock = null, ISynchronizationStatusService? status = null) : BackgroundService {
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly Guid _instanceId = Guid.NewGuid();
    private volatile WorkerSchedule _schedule = new(false, null);
    private sealed record WorkerSchedule(bool IsSyncing, DateTimeOffset? NextSyncUtc);
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken) {
        logger.LogInformation("Worker started");
        try {
            await Task.WhenAll(RunDataFetchingLoop(stoppingToken), RunHeartbeatLoop(stoppingToken), status == null ? Task.CompletedTask : RunStatusLoop(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
        finally {
            if (status != null) { await status.StopWorkerAsync(_instanceId); }
            logger.LogInformation("Worker stopped");
        }
    }

    private async Task RunStatusLoop(CancellationToken stoppingToken) {
        while (!stoppingToken.IsCancellationRequested) {
            var schedule = _schedule;
            await status!.ReportWorkerAsync(_instanceId, _clock.GetUtcNow(), schedule.IsSyncing, schedule.NextSyncUtc, stoppingToken);
            await Task.Delay(TimeSpan.FromSeconds(3), stoppingToken);
        }
    }

    private async Task RunHeartbeatLoop(CancellationToken stoppingToken) {
        DateTimeOffset? lastHeartbeat = null;
        while (!stoppingToken.IsCancellationRequested) {
            var diagnostics = await settingsReader.GetDiagnosticsAsync(stoppingToken);
            var interval = TimeSpan.FromSeconds(Math.Clamp(diagnostics.HeartbeatSeconds, 1, DiagnosticsSettings.MaximumHeartbeatSeconds));
            var now = _clock.GetUtcNow();
            if (lastHeartbeat == null || now - lastHeartbeat.Value >= interval) {
                logger.LogDebug("Worker heartbeat");
                lastHeartbeat = now;
            }
            await Task.Delay(PollInterval, stoppingToken);
        }
    }

    private async Task RunDataFetchingLoop(CancellationToken stoppingToken) {
        bool? previouslyEnabled = null;
        DateTimeOffset? lastCompleted = null;
        var settingsUnavailable = false;

        while (!stoppingToken.IsCancellationRequested) {
            RuntimeSettings settings;
            try {
                settings = await settingsReader.GetAsync(stoppingToken);
                if (settingsUnavailable) { logger.LogInformation("Worker settings available again"); }
                settingsUnavailable = false;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) {
                if (!settingsUnavailable) { logger.LogWarning(ex, "Worker settings unavailable. Automatic synchronization paused until settings can be read"); }
                settingsUnavailable = true;
                _schedule = new(false, null);
                await Task.Delay(PollInterval, stoppingToken);
                continue;
            }

            var now = _clock.GetUtcNow();
            if (previouslyEnabled != settings.Worker.Enabled) {
                logger.LogInformation("Automatic synchronization {State}", settings.Worker.Enabled ? "enabled" : "paused");
                if (settings.Worker.Enabled) { lastCompleted = null; }
                previouslyEnabled = settings.Worker.Enabled;
            }

            var interval = TimeSpan.FromMinutes(Math.Clamp(settings.Worker.IntervalMinutes, 1, WorkerSettings.MaximumIntervalMinutes));
            _schedule = new(false, settings.Worker.Enabled ? lastCompleted?.Add(interval) ?? now : null);
            if (settings.Worker.Enabled && (lastCompleted == null || now - lastCompleted.Value >= interval)) {
                _schedule = new(true, null);
                try {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    await scope.ServiceProvider.GetRequiredService<ISyncService>().RunSync(stoppingToken, automatic: true);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception) { logger.LogWarning("Sync cycle failed. Worker will retry after {Interval}", interval); }
                lastCompleted = _clock.GetUtcNow();
                _schedule = new(false, lastCompleted.Value.Add(interval));
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }
}
