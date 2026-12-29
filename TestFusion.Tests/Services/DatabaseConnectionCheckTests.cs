using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using TestFusion.Data;
using TestFusion.Services.Services;

namespace TestFusion.Tests.Services;

public class DatabaseConnectionCheckTests {
    [Fact]
    public async Task CanConnectAsync_ReachableDatabase_ReturnsTrue() {
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseSqlite("Data Source=:memory:"));
        await using var provider = services.BuildServiceProvider();
        var check = new DatabaseConnectionCheck(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DatabaseConnectionCheck>.Instance);
        Assert.True(await check.CanConnectAsync());
    }

    [Fact]
    public async Task CanConnectAsync_MissingReadOnlyDatabase_ReturnsFalse() {
        var services = new ServiceCollection();
        var missing = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "testfusion.db");
        services.AddDbContext<AppDbContext>(options => options.UseSqlite(new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder {
            DataSource = missing,
            Mode = Microsoft.Data.Sqlite.SqliteOpenMode.ReadOnly
        }.ToString()));
        await using var provider = services.BuildServiceProvider();
        var check = new DatabaseConnectionCheck(provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<DatabaseConnectionCheck>.Instance);
        Assert.False(await check.CanConnectAsync());
    }
}
