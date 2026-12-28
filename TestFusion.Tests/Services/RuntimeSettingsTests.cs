using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;
using TestFusion.Services.Services;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class RuntimeSettingsTests {
    [Fact]
    public async Task SettingsService_SavesNormalAndDebugSettingsIndependently() {
        await using var db = TestData.CreateInMemoryContext();
        var service = new SettingsService(db, new TestSecretProtector(), NullLogger<SettingsService>.Instance);
        var normal = await service.GetForEditAsync();
        normal.Worker.IntervalMinutes = 90;
        normal.Worker.ManualMaxReportsPerSync = 12;
        normal.Worker.AutomaticMaxReportsPerSync = 25;
        await service.UpdateAsync(normal);
        normal.Worker.Enabled = false;
        await service.UpdateAsync(normal);

        await service.UpdateDebugAsync(true, PageNavigationDefaults.Create(), new DiagnosticsSettings {
            HeartbeatSeconds = 15, RetentionDays = 7, CarbonXMs = 9000
        });

        db.ChangeTracker.Clear();
        var updated = await service.GetForEditAsync();
        Assert.False(updated.Worker.Enabled);
        Assert.Equal(90, updated.Worker.IntervalMinutes);
        Assert.Equal(12, updated.Worker.ManualMaxReportsPerSync);
        Assert.Equal(25, updated.Worker.AutomaticMaxReportsPerSync);
        Assert.Equal(15, updated.Diagnostics.HeartbeatSeconds);
        Assert.Equal(7, updated.Diagnostics.RetentionDays);
        Assert.Equal(9000, updated.Diagnostics.CarbonXMs);

        updated.Worker.IntervalMinutes = 120;
        updated.Worker.ManualMaxReportsPerSync = 0;
        updated.Worker.AutomaticMaxReportsPerSync = -1;
        updated.Diagnostics.RetentionDays = 99;
        await service.UpdateAsync(updated);
        await service.ResetToDefaultsAsync();

        db.ChangeTracker.Clear();
        var restored = await service.GetForEditAsync();
        Assert.False(restored.Worker.Enabled);
        Assert.Equal(90, restored.Worker.IntervalMinutes);
        Assert.Equal(0, restored.Worker.ManualMaxReportsPerSync);
        Assert.Equal(25, restored.Worker.AutomaticMaxReportsPerSync);
        Assert.Equal(7, restored.Diagnostics.RetentionDays);
        Assert.Equal(9000, restored.Diagnostics.CarbonXMs);
        Assert.True(restored.ShowDebugInformation);
    }

    [Fact]
    public async Task SettingsService_DisabledWorkerPreservesIntervalAndIgnoresInactiveValue() {
        await using var db = TestData.CreateInMemoryContext();
        var service = new SettingsService(db, new TestSecretProtector(), NullLogger<SettingsService>.Instance);
        var normal = await service.GetForEditAsync();
        normal.Worker.IntervalMinutes = 180;
        await service.UpdateAsync(normal);

        normal.Worker.Enabled = false;
        normal.Worker.IntervalMinutes = 0;
        await service.UpdateAsync(normal);

        db.ChangeTracker.Clear();
        var paused = await service.GetForEditAsync();
        Assert.False(paused.Worker.Enabled);
        Assert.Equal(180, paused.Worker.IntervalMinutes);

        paused.Worker.Enabled = true;
        paused.Worker.IntervalMinutes = 60;
        await service.UpdateAsync(paused);

        db.ChangeTracker.Clear();
        var resumed = await service.GetForEditAsync();
        Assert.True(resumed.Worker.Enabled);
        Assert.Equal(60, resumed.Worker.IntervalMinutes);
    }

    [Fact]
    public async Task SettingsService_RejectsInvalidRuntimeValues() {
        await using var db = TestData.CreateInMemoryContext();
        var service = new SettingsService(db, new TestSecretProtector(), NullLogger<SettingsService>.Instance);
        var normal = await service.GetForEditAsync();
        normal.Worker.IntervalMinutes = 0;

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(normal));
        await Assert.ThrowsAsync<ValidationException>(() => service.UpdateDebugAsync(false, PageNavigationDefaults.Create(), new DiagnosticsSettings { RetentionDays = 0 }));

        Assert.Equal(720, (await service.GetAsync()).DataFetchingIntervalMinutes);
        Assert.Equal(30, (await service.GetAsync()).LogRetentionDays);
    }

    [Fact]
    public async Task SettingsService_RejectsNegativeReportLimitEvenWhenWorkerIsDisabled() {
        await using var db = TestData.CreateInMemoryContext();
        var service = new SettingsService(db, new TestSecretProtector(), NullLogger<SettingsService>.Instance);
        var normal = await service.GetForEditAsync();
        normal.Worker.Enabled = false;
        normal.Worker.ManualMaxReportsPerSync = -1;

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(normal));
        Assert.Equal(WorkerSettings.DefaultMaxReportsPerSync, (await service.GetAsync()).ManualMaxReportsPerSync);
    }

    [Fact]
    public async Task SettingsService_RejectsNegativeAutomaticReportLimitWhenWorkerIsEnabled() {
        await using var db = TestData.CreateInMemoryContext();
        var service = new SettingsService(db, new TestSecretProtector(), NullLogger<SettingsService>.Instance);
        var normal = await service.GetForEditAsync();
        normal.Worker.AutomaticMaxReportsPerSync = -1;

        await Assert.ThrowsAsync<ArgumentException>(() => service.UpdateAsync(normal));
        Assert.Equal(WorkerSettings.DefaultMaxReportsPerSync, (await service.GetAsync()).AutomaticMaxReportsPerSync);
    }

    [Fact]
    public async Task RuntimeReader_UsesDatabaseAndDoesNotCreateSettingsRow() {
        var services = new ServiceCollection();
        var name = Guid.NewGuid().ToString();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(name));
        using var provider = services.BuildServiceProvider();

        using (var initialReader = new RuntimeSettingsReader(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<RuntimeSettingsReader>.Instance)) {
            var defaults = await initialReader.GetAsync();
            Assert.True(defaults.Worker.Enabled);
            Assert.False(defaults.HasCarbonXCredentials);
            Assert.Equal(720, defaults.Worker.IntervalMinutes);
            Assert.Equal(5, defaults.Worker.ManualMaxReportsPerSync);
            Assert.Equal(5, defaults.Worker.AutomaticMaxReportsPerSync);
            Assert.Equal(6000, defaults.Diagnostics.CarbonXMs);
        }

        await using (var scope = provider.CreateAsyncScope()) {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Empty(db.ApplicationSettings);
            db.ApplicationSettings.Add(new ApplicationSettings {
                Id = 1, WorkerEnabled = false, DataFetchingIntervalMinutes = 60, ManualMaxReportsPerSync = 25, AutomaticMaxReportsPerSync = 50,
                WorkerHeartbeatSeconds = 15, LogRetentionDays = 14, SlowRequestMs = 5000,
                CarbonXEmailEncrypted = "configured-email", CarbonXPasswordEncrypted = "configured-password"
            });
            await db.SaveChangesAsync();
        }

        using var reader = new RuntimeSettingsReader(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<RuntimeSettingsReader>.Instance);
        var settings = await reader.GetAsync();
        Assert.False(settings.Worker.Enabled);
        Assert.True(settings.HasCarbonXCredentials);
        Assert.Equal(60, settings.Worker.IntervalMinutes);
        Assert.Equal(25, settings.Worker.ManualMaxReportsPerSync);
        Assert.Equal(50, settings.Worker.AutomaticMaxReportsPerSync);
        Assert.Equal(15, settings.Diagnostics.HeartbeatSeconds);
        Assert.Equal(14, settings.Diagnostics.RetentionDays);
        Assert.Equal(5000, settings.Diagnostics.RequestMs);
    }

    [Theory]
    [InlineData(null, "encrypted", false)]
    [InlineData("encrypted", null, false)]
    [InlineData("", "encrypted", false)]
    [InlineData("encrypted", "encrypted", true)]
    public async Task RuntimeReader_RequiresBothCredentialFields(string? email, string? password, bool configured) {
        var services = new ServiceCollection();
        var name = Guid.NewGuid().ToString();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(name));
        await using var provider = services.BuildServiceProvider();
        await using (var scope = provider.CreateAsyncScope()) {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await db.ApplicationSettings.SingleOrDefaultAsync();
            if (settings == null) {
                settings = new ApplicationSettings { Id = 1 };
                db.ApplicationSettings.Add(settings);
            }
            settings.CarbonXEmailEncrypted = email;
            settings.CarbonXPasswordEncrypted = password;
            await db.SaveChangesAsync();
        }

        using var reader = new RuntimeSettingsReader(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<RuntimeSettingsReader>.Instance);
        Assert.Equal(configured, (await reader.GetAsync()).HasCarbonXCredentials);
    }

    [Fact]
    public void LogRetention_CleansOnlyOwnLogFilesOlderThanRetention() {
        var directory = Directory.CreateTempSubdirectory("TestFusion-logs-");
        try {
            var oldWeb = Path.Combine(directory.FullName, "web-old.jsonl");
            var oldWorker = Path.Combine(directory.FullName, "worker-old.jsonl");
            var newWeb = Path.Combine(directory.FullName, "web-new.jsonl");
            var oldMaui = Path.Combine(directory.FullName, "maui-old.jsonl");
            foreach (var file in new[] { oldWeb, oldWorker, newWeb, oldMaui }) { File.WriteAllText(file, "{}"); }
            File.SetLastWriteTimeUtc(oldWeb, DateTime.UtcNow.AddDays(-10));
            File.SetLastWriteTimeUtc(oldWorker, DateTime.UtcNow.AddDays(-10));
            File.SetLastWriteTimeUtc(oldMaui, DateTime.UtcNow.AddDays(-10));

            Assert.Equal(1, LogFileMaintenance.Cleanup(directory.FullName, 7, "web-"));
            Assert.False(File.Exists(oldWeb));
            Assert.True(File.Exists(oldWorker));
            Assert.True(File.Exists(newWeb));
            Assert.True(File.Exists(oldMaui));
            Assert.Equal(1, LogFileMaintenance.Cleanup(directory.FullName, 7, "maui-"));
            Assert.False(File.Exists(oldMaui));
            Assert.True(File.Exists(oldWorker));
        }
        finally { directory.Delete(true); }
    }

    private sealed class TestSecretProtector : ISecretProtector {
        public string Protect(string value) => value;
        public string Unprotect(string value) => value;
    }
}
