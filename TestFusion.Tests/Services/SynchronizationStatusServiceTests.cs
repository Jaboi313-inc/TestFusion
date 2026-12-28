using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Models;
using TestFusion.Data;
using TestFusion.Services.Services;

namespace TestFusion.Tests.Services;

public class SynchronizationStatusServiceTests {
    [Fact]
    public async Task WorkerHeartbeatAndManualCompletion_AreStoredIndependently() {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        await using var provider = services.BuildServiceProvider();
        await using (var scope = provider.CreateAsyncScope()) {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
        }

        var service = new SynchronizationStatusService(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<SynchronizationStatusService>.Instance);
        var now = DateTimeOffset.UtcNow;
        var worker = Guid.NewGuid();
        var next = now.AddHours(12);

        await service.ReportWorkerAsync(worker, now, false, next);
        await service.RecordSuccessfulSyncAsync(now);

        var waiting = await service.GetAsync();
        Assert.Equal(WorkerStatus.WaitingForCredentials, waiting.Worker);
        Assert.False(waiting.HasCarbonXCredentials);
        Assert.Null(waiting.NextAutomaticSyncUtc);

        await using (var scope = provider.CreateAsyncScope()) {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await db.ApplicationSettings.SingleOrDefaultAsync();
            if (settings == null) {
                settings = new ApplicationSettings { Id = 1 };
                db.ApplicationSettings.Add(settings);
            }
            settings.CarbonXEmailEncrypted = "configured-email";
            settings.CarbonXPasswordEncrypted = "configured-password";
            await db.SaveChangesAsync();
        }

        var running = await service.GetAsync();
        Assert.Equal(WorkerStatus.Running, running.Worker);
        Assert.True(running.HasCarbonXCredentials);
        Assert.Equal(now, running.LastSuccessfulSyncUtc);
        Assert.Equal(next, running.NextAutomaticSyncUtc);

        await service.StopWorkerAsync(Guid.NewGuid());
        Assert.Equal(WorkerStatus.Running, (await service.GetAsync()).Worker);

        await service.StopWorkerAsync(worker);
        var stopped = await service.GetAsync();
        Assert.Equal(WorkerStatus.Stopped, stopped.Worker);
        Assert.Equal(now, stopped.LastSuccessfulSyncUtc);
        Assert.Null(stopped.NextAutomaticSyncUtc);
    }
}
