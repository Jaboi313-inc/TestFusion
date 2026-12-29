using TestFusion.Core.Models;

namespace TestFusion.Core.Interfaces;

public interface ISynchronizationStatusService {
    Task<SynchronizationStatus> GetAsync(CancellationToken cancellationToken = default);
    Task ReportWorkerAsync(Guid instanceId, DateTimeOffset heartbeatUtc, bool synchronizing, DateTimeOffset? nextSyncUtc, CancellationToken cancellationToken = default);
    Task StopWorkerAsync(Guid instanceId, CancellationToken cancellationToken = default);
    Task RecordSuccessfulSyncAsync(DateTimeOffset completedUtc, CancellationToken cancellationToken = default);
}
