namespace TestFusion.Core.Models;

public sealed class SynchronizationStatusRecord {
    public int Id { get; set; } = 1;
    public Guid? WorkerInstanceId { get; set; }
    public DateTimeOffset? WorkerHeartbeatUtc { get; set; }
    public bool AutomaticSyncInProgress { get; set; }
    public DateTimeOffset? NextAutomaticSyncUtc { get; set; }
    public DateTimeOffset? LastSuccessfulSyncUtc { get; set; }
}

public enum WorkerStatus {
    Unavailable,
    Stopped,
    Paused,
    Running,
    Synchronizing,
    WaitingForCredentials
}

public sealed record SynchronizationStatus(WorkerStatus Worker, DateTimeOffset? LastSuccessfulSyncUtc, DateTimeOffset? NextAutomaticSyncUtc) {
    public bool DatabaseUnavailable { get; init; }
    public bool? HasCarbonXCredentials { get; init; }
    public static SynchronizationStatus Unavailable { get; } = new(WorkerStatus.Unavailable, null, null);

    public static SynchronizationStatus From(SynchronizationStatusRecord? record, bool automaticEnabled, DateTimeOffset now, bool? hasCarbonXCredentials = null) {
        var active = record?.WorkerHeartbeatUtc is { } heartbeat && heartbeat >= now.AddSeconds(-15) && heartbeat <= now.AddSeconds(5);
        var state = !active ? WorkerStatus.Stopped
            : record!.AutomaticSyncInProgress ? WorkerStatus.Synchronizing
            : !automaticEnabled ? WorkerStatus.Paused
            : hasCarbonXCredentials == false ? WorkerStatus.WaitingForCredentials : WorkerStatus.Running;
        return new(state, record?.LastSuccessfulSyncUtc, state == WorkerStatus.Running ? record?.NextAutomaticSyncUtc : null) {
            HasCarbonXCredentials = hasCarbonXCredentials
        };
    }
}
