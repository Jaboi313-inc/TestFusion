using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class SynchronizationStatusTests {
    private static readonly DateTimeOffset Now = new(2026, 12, 26, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(true, false, 0, WorkerStatus.Running)]
    [InlineData(true, false, 15, WorkerStatus.Running)]
    [InlineData(true, false, 16, WorkerStatus.Stopped)]
    [InlineData(false, false, 0, WorkerStatus.Paused)]
    [InlineData(false, true, 0, WorkerStatus.Synchronizing)]
    [InlineData(true, true, 0, WorkerStatus.Synchronizing)]
    [InlineData(true, true, 20, WorkerStatus.Stopped)]
    public void From_ReturnsStatusAndOnlyShowsNextTimeForActiveSchedule(bool enabled, bool synchronizing, int secondsSinceHeartbeat, WorkerStatus expected) {
        var record = new SynchronizationStatusRecord {
            WorkerHeartbeatUtc = Now.AddSeconds(-secondsSinceHeartbeat),
            AutomaticSyncInProgress = synchronizing,
            LastSuccessfulSyncUtc = Now.AddHours(-1),
            NextAutomaticSyncUtc = Now.AddHours(11)
        };

        var status = SynchronizationStatus.From(record, enabled, Now);

        Assert.Equal(expected, status.Worker);
        Assert.Equal(record.LastSuccessfulSyncUtc, status.LastSuccessfulSyncUtc);
        Assert.Equal(expected == WorkerStatus.Running ? record.NextAutomaticSyncUtc : null, status.NextAutomaticSyncUtc);
    }

    [Fact]
    public void From_WorkerHasNotStarted_ReturnsStoppedWithoutDates() {
        var status = SynchronizationStatus.From(new SynchronizationStatusRecord(), true, Now);
        Assert.Equal(WorkerStatus.Stopped, status.Worker);
        Assert.Null(status.LastSuccessfulSyncUtc);
        Assert.Null(status.NextAutomaticSyncUtc);
    }
}
