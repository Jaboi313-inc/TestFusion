using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;

namespace TestFusion.Services.Services;

public sealed class SynchronizationStatusService(IServiceScopeFactory scopeFactory, ILogger<SynchronizationStatusService> logger) : ISynchronizationStatusService {
    private int _readFailed;
    private int _writeFailed;

    public async Task<SynchronizationStatus> GetAsync(CancellationToken cancellationToken = default) {
        try {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var record = await db.SynchronizationStatuses.AsNoTracking().SingleOrDefaultAsync(x => x.Id == 1, timeout.Token);
            var settings = await db.ApplicationSettings.AsNoTracking().Where(x => x.Id == 1)
                .Select(x => new {
                    x.WorkerEnabled,
                    HasCarbonXCredentials = x.CarbonXEmailEncrypted != null && x.CarbonXEmailEncrypted != "" &&
                        x.CarbonXPasswordEncrypted != null && x.CarbonXPasswordEncrypted != ""
                }).SingleOrDefaultAsync(timeout.Token);
            Interlocked.Exchange(ref _readFailed, 0);
            return SynchronizationStatus.From(record, settings?.WorkerEnabled ?? true, DateTimeOffset.UtcNow, settings?.HasCarbonXCredentials ?? false);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) {
            if (Interlocked.Exchange(ref _readFailed, 1) == 0) { logger.LogWarning(exception, "Synchronization status unavailable"); }
            return SynchronizationStatus.Unavailable with { DatabaseUnavailable = DatabaseConnectionFailure.IsUnavailable(exception) || exception is OperationCanceledException };
        }
    }

    public Task ReportWorkerAsync(Guid instanceId, DateTimeOffset heartbeatUtc, bool synchronizing, DateTimeOffset? nextSyncUtc, CancellationToken cancellationToken = default) =>
        WriteAsync((db, token) => db.SynchronizationStatuses.Where(x => x.Id == 1)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.WorkerInstanceId, (Guid?)instanceId)
                .SetProperty(x => x.WorkerHeartbeatUtc, (DateTimeOffset?)heartbeatUtc.ToUniversalTime())
                .SetProperty(x => x.AutomaticSyncInProgress, synchronizing)
                .SetProperty(x => x.NextAutomaticSyncUtc, nextSyncUtc.HasValue ? nextSyncUtc.Value.ToUniversalTime() : (DateTimeOffset?)null), token), cancellationToken);

    public Task StopWorkerAsync(Guid instanceId, CancellationToken cancellationToken = default) =>
        WriteAsync((db, token) => db.SynchronizationStatuses.Where(x => x.Id == 1 && x.WorkerInstanceId == instanceId)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(x => x.WorkerInstanceId, (Guid?)null)
                .SetProperty(x => x.WorkerHeartbeatUtc, (DateTimeOffset?)null)
                .SetProperty(x => x.AutomaticSyncInProgress, false)
                .SetProperty(x => x.NextAutomaticSyncUtc, (DateTimeOffset?)null), token), cancellationToken);

    public Task RecordSuccessfulSyncAsync(DateTimeOffset completedUtc, CancellationToken cancellationToken = default) =>
        WriteAsync((db, token) => db.SynchronizationStatuses.Where(x => x.Id == 1)
            .ExecuteUpdateAsync(setters => setters.SetProperty(x => x.LastSuccessfulSyncUtc, (DateTimeOffset?)completedUtc.ToUniversalTime()), token), cancellationToken);

    private async Task WriteAsync(Func<AppDbContext, CancellationToken, Task<int>> write, CancellationToken cancellationToken) {
        try {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(4));
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await write(db, timeout.Token);
            Interlocked.Exchange(ref _writeFailed, 0);
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) {
            if (Interlocked.Exchange(ref _writeFailed, 1) == 0) { logger.LogWarning(exception, "Could not update synchronization status"); }
        }
    }
}
