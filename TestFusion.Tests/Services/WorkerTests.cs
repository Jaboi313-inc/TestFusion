using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class WorkerTests {
    [Fact]
    public async Task Worker_StartsSyncLoop() {
        var sync = new FakeSyncService();
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, new TestRuntimeSettingsReader());

        await worker.StartAsync(CancellationToken.None);
        try {
            await sync.FirstCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(sync.CallCount >= 1);
            Assert.True(sync.LastAutomatic);
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Worker_WhenDisabled_DoesNotStartSyncUntilEnabled() {
        var sync = new FakeSyncService();
        var reader = new TestRuntimeSettingsReader { Settings = new(new WorkerSettings { Enabled = false }, new DiagnosticsSettings()) { HasCarbonXCredentials = true } };
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, reader);

        await worker.StartAsync(CancellationToken.None);
        try {
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.False(sync.FirstCall.Task.IsCompleted);

            reader.Settings = new(new WorkerSettings { Enabled = true }, new DiagnosticsSettings()) { HasCarbonXCredentials = true };
            await sync.FirstCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Worker_WhenCredentialsMissing_WaitsUntilConfigured() {
        var sync = new FakeSyncService();
        var reader = new TestRuntimeSettingsReader { Settings = new(new WorkerSettings { Enabled = true }, new DiagnosticsSettings()) };
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, reader);

        await worker.StartAsync(CancellationToken.None);
        try {
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.False(sync.FirstCall.Task.IsCompleted);

            reader.Settings = reader.Settings with { HasCarbonXCredentials = true };
            await sync.FirstCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Worker_WhenSettingsUnavailable_DoesNotSyncUntilAvailable() {
        var sync = new FakeSyncService();
        var reader = new TestRuntimeSettingsReader { ReadFailed = true };
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, reader);

        await worker.StartAsync(CancellationToken.None);
        try {
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.False(sync.FirstCall.Task.IsCompleted);
            reader.ReadFailed = false;
            await sync.FirstCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Worker_WhenSyncFails_RetriesUsingUpdatedInterval() {
        var sync = new FakeSyncService { FailuresBeforeSuccess = 1 };
        var reader = new TestRuntimeSettingsReader();
        var clock = new TestClock();
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, reader, clock);

        await worker.StartAsync(CancellationToken.None);
        try {
            await sync.FirstCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
            // Wait until the first cycle records completion before advancing the clock.
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.False(sync.SecondCall.Task.IsCompleted);
            reader.Settings = new(new WorkerSettings { IntervalMinutes = 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true };
            clock.Advance(TimeSpan.FromMinutes(2));
            await sync.SecondCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Worker_WhenDisabledAfterSync_DoesNotStartAnotherCycle() {
        var sync = new FakeSyncService();
        var reader = new TestRuntimeSettingsReader { Settings = new(new WorkerSettings { IntervalMinutes = 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true } };
        var clock = new TestClock();
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, reader, clock);

        await worker.StartAsync(CancellationToken.None);
        try {
            await sync.FirstCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
            reader.Settings = new(new WorkerSettings { Enabled = false, IntervalMinutes = 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true };
            clock.Advance(TimeSpan.FromMinutes(2));
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.False(sync.SecondCall.Task.IsCompleted);
            reader.Settings = new(new WorkerSettings { Enabled = true, IntervalMinutes = 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true };
            await sync.SecondCall.Task.WaitAsync(TimeSpan.FromSeconds(5));
        }
        finally { await worker.StopAsync(CancellationToken.None); }
    }

    [Fact]
    public async Task Worker_DisablingDuringSync_LetsActiveCycleFinish() {
        var sync = new BlockingSyncService();
        var reader = new TestRuntimeSettingsReader { Settings = new(new WorkerSettings { IntervalMinutes = 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true } };
        var clock = new TestClock();
        using var provider = BuildProvider(sync);
        using var worker = CreateWorker(provider, reader, clock);

        await worker.StartAsync(CancellationToken.None);
        try {
            await sync.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            reader.Settings = new(new WorkerSettings { Enabled = false, IntervalMinutes = 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true };
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.False(sync.Finished.Task.IsCompleted);

            sync.Release.TrySetResult(true);
            await sync.Finished.Task.WaitAsync(TimeSpan.FromSeconds(5));
            clock.Advance(TimeSpan.FromMinutes(2));
            await Task.Delay(TimeSpan.FromMilliseconds(1500));
            Assert.Equal(1, sync.CallCount);
        }
        finally {
            sync.Release.TrySetResult(true);
            await worker.StopAsync(CancellationToken.None);
        }
    }

    private sealed class BlockingSyncService : ISyncService {
        private int _callCount;
        public int CallCount => Volatile.Read(ref _callCount);
        public TaskCompletionSource<bool> Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> Finished { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<int> RunSync(CancellationToken ct = default, bool automatic = false) {
            Interlocked.Increment(ref _callCount);
            Started.TrySetResult(true);
            await Release.Task.WaitAsync(ct);
            Finished.TrySetResult(true);
            return 0;
        }
    }

    private static ServiceProvider BuildProvider(ISyncService sync) {
        var services = new ServiceCollection();
        services.AddScoped<ISyncService>(_ => sync);
        return services.BuildServiceProvider();
    }

    private static Worker CreateWorker(ServiceProvider provider, TestRuntimeSettingsReader reader, TimeProvider? clock = null) {
        return new Worker(NullLogger<Worker>.Instance, reader, provider.GetRequiredService<IServiceScopeFactory>(), clock);
    }

    private sealed class TestClock : TimeProvider {
        private long _ticks = DateTimeOffset.UtcNow.UtcTicks;

        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

        public void Advance(TimeSpan interval) => Interlocked.Add(ref _ticks, interval.Ticks);
    }
}
