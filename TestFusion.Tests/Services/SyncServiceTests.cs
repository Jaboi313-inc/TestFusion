using TestFusion.Services.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class SyncServiceTests
{
    [Fact]
    public async Task RunSync_NoNewIds_DoesNotFetchReports()
    {
        var fakePlaywright = new FakePlaywright { Ids = ["existing-1"] };
        using var root = BuildProvider(fakePlaywright);

        await using (var seedScope = root.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TestReports.Add(TestData.CreateReport("existing-1"));
            await db.SaveChangesAsync();
        }

        var service = CreateService(root);

        var storedCount = await service.RunSync();

        Assert.Equal(0, storedCount);
        Assert.Empty(fakePlaywright.RequestedIds);

        await using var assertScope = root.CreateAsyncScope();
        var assertDb = assertScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Single(assertDb.TestReports);
    }

    [Theory]
    [InlineData(false, 5, 5)]
    [InlineData(false, 2, 2)]
    [InlineData(false, 7, 7)]
    [InlineData(false, 20, 8)]
    [InlineData(false, 0, 8)]
    [InlineData(true, 3, 3)]
    [InlineData(true, 7, 7)]
    [InlineData(true, 0, 8)]
    public async Task RunSync_UsesConfiguredReportLimit(bool automatic, int limit, int expectedCount)
    {
        var ids = Enumerable.Range(1, 8).Select(x => $"new-{x}").ToList();
        var fakePlaywright = new FakePlaywright { Ids = ids };

        foreach (var id in ids)
            fakePlaywright.JsonById[id] = TestData.CreateSourceJson(id);

        using var root = BuildProvider(fakePlaywright);
        var reader = new TestRuntimeSettingsReader {
            Settings = new(new WorkerSettings { Enabled = automatic, ManualMaxReportsPerSync = automatic ? 1 : limit, AutomaticMaxReportsPerSync = automatic ? limit : 1 }, new DiagnosticsSettings()) { HasCarbonXCredentials = true }
        };
        var service = CreateService(root, reader);

        var storedCount = await service.RunSync(automatic: automatic);

        Assert.Equal(expectedCount, storedCount);
        Assert.Equal(ids.Take(expectedCount), fakePlaywright.RequestedIds);

        await using var scope = root.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(expectedCount, db.TestReports.Count());
        Assert.All(db.TestReports, report => Assert.StartsWith("new-", report.Id));
    }

    [Fact]
    public async Task RunSync_IgnoresIdsAlreadyStored()
    {
        var fakePlaywright = new FakePlaywright { Ids = ["existing", "new"] };
        fakePlaywright.JsonById["new"] = TestData.CreateSourceJson("new");

        using var root = BuildProvider(fakePlaywright);

        await using (var seedScope = root.CreateAsyncScope())
        {
            var db = seedScope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.TestReports.Add(TestData.CreateReport("existing"));
            await db.SaveChangesAsync();
        }

        var service = CreateService(root);
        var storedCount = await service.RunSync();

        Assert.Equal(1, storedCount);
        Assert.Equal(new[] { "new" }, fakePlaywright.RequestedIds);

        await using var assertScope = root.CreateAsyncScope();
        var assertDb = assertScope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.Equal(2, assertDb.TestReports.Count());
    }

    [Fact]
    public async Task RunSync_PlaywrightFailure_IsRethrown()
    {
        var expected = new InvalidOperationException("Source failed");
        var fakePlaywright = new FakePlaywright { GetAllIdsException = expected };
        using var root = BuildProvider(fakePlaywright);
        var service = CreateService(root);

        var actual = await Assert.ThrowsAsync<InvalidOperationException>(() => service.RunSync());

        Assert.Same(expected, actual);
    }

    [Fact]
    public async Task RunSync_CancelledToken_ThrowsOperationCanceledException()
    {
        var fakePlaywright = new FakePlaywright { Ids = ["new"] };
        using var root = BuildProvider(fakePlaywright);
        var service = CreateService(root);
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.RunSync(cts.Token));
    }

    [Fact]
    public async Task RunSync_ConcurrentRequests_FetchEachReportOnlyOnce() {
        var playwright = new BlockingPlaywright();
        using var root = BuildProvider(playwright);
        var firstService = CreateService(root);
        var secondService = CreateService(root);
        var first = firstService.RunSync();

        Task<int>? second = null;
        try {
            await playwright.FetchStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            second = secondService.RunSync(automatic: true);
            Assert.False(second.IsCompleted);
            Assert.Equal(1, playwright.ListCalls);

            playwright.ReleaseFetch.TrySetResult(true);
            Assert.Equal(1, await first.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(0, await second.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(1, playwright.FetchCalls);

            await using var scope = root.CreateAsyncScope();
            Assert.Single(await scope.ServiceProvider.GetRequiredService<AppDbContext>().TestReports.ToListAsync());
        } finally {
            playwright.ReleaseFetch.TrySetResult(true);
            await first.WaitAsync(TimeSpan.FromSeconds(5));
            if (second != null) { await second.WaitAsync(TimeSpan.FromSeconds(5)); }
        }
    }

    [Fact]
    public async Task RunSync_CancelledWhileWaiting_ReleasesTheQueue() {
        var playwright = new BlockingPlaywright();
        using var root = BuildProvider(playwright);
        var first = CreateService(root).RunSync();

        try {
            await playwright.FetchStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
            using var cancellation = new CancellationTokenSource();
            var second = CreateService(root).RunSync(cancellation.Token);
            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.False(first.IsCompleted);

            playwright.ReleaseFetch.TrySetResult(true);
            Assert.Equal(1, await first.WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(0, await CreateService(root).RunSync().WaitAsync(TimeSpan.FromSeconds(5)));
            Assert.Equal(1, playwright.FetchCalls);
        } finally {
            playwright.ReleaseFetch.TrySetResult(true);
            await first.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }

    [Fact]
    public async Task RunSync_AutomaticAndDisabled_DoesNotContactCarbonX() {
        var playwright = new FakePlaywright { GetAllIdsException = new InvalidOperationException("CarbonX must not be contacted") };
        using var root = BuildProvider(playwright);
        var reader = new TestRuntimeSettingsReader {
            Settings = new(new WorkerSettings { Enabled = false }, new DiagnosticsSettings()) { HasCarbonXCredentials = true }
        };

        Assert.Equal(0, await CreateService(root, reader).RunSync(automatic: true));
        Assert.Empty(playwright.RequestedIds);
    }

    [Fact]
    public async Task RunSync_AutomaticWithoutCredentials_DoesNotContactCarbonX() {
        var playwright = new FakePlaywright { GetAllIdsException = new InvalidOperationException("CarbonX must not be contacted") };
        using var root = BuildProvider(playwright);
        var reader = new TestRuntimeSettingsReader {
            Settings = new(new WorkerSettings { Enabled = true }, new DiagnosticsSettings())
        };
        Assert.Equal(0, await CreateService(root, reader).RunSync(automatic: true));
        Assert.Empty(playwright.RequestedIds);
    }

    [Fact]
    public async Task RunSync_DuplicateSourceIds_FetchesEachReportOnce() {
        var playwright = new FakePlaywright { Ids = ["new", "new"] };
        playwright.JsonById["new"] = TestData.CreateSourceJson("new");
        using var root = BuildProvider(playwright);

        Assert.Equal(1, await CreateService(root).RunSync());
        Assert.Equal(new[] { "new" }, playwright.RequestedIds);
    }

    private sealed class BlockingPlaywright : IPlaywright {
        private int _listCalls;
        private int _fetchCalls;
        public int ListCalls => Volatile.Read(ref _listCalls);
        public int FetchCalls => Volatile.Read(ref _fetchCalls);
        public TaskCompletionSource<bool> FetchStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<bool> ReleaseFetch { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public Task<List<string>> GetAllIDs() {
            Interlocked.Increment(ref _listCalls);
            return Task.FromResult(new List<string> { "new" });
        }

        public async Task<string> GetDataForId(string id) {
            Interlocked.Increment(ref _fetchCalls);
            FetchStarted.TrySetResult(true);
            await ReleaseFetch.Task;
            return TestData.CreateSourceJson(id);
        }
    }

    private static ServiceProvider BuildProvider(IPlaywright fakePlaywright)
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var services = new ServiceCollection();

        services.AddSingleton(connection);
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(connection));
        services.AddScoped<IPlaywright>(_ => fakePlaywright);

        var provider = services.BuildServiceProvider();

        using var scope = provider.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Database.EnsureCreated();

        return provider;
    }

    private static SyncService CreateService(ServiceProvider provider, TestRuntimeSettingsReader? reader = null)
    {
        return new SyncService(
            provider.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<SyncService>.Instance,
            new JSONService(new TimeZoneService()),
            reader ?? new TestRuntimeSettingsReader());
    }
}
