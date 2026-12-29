using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Data;

namespace TestFusion.Services.Services;

public sealed class DatabaseConnectionCheck(IServiceScopeFactory scopeFactory, ILogger<DatabaseConnectionCheck> logger) : IDatabaseConnectionCheck {
    public async Task<bool> CanConnectAsync(CancellationToken cancellationToken = default) {
        try {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var connected = await db.Database.CanConnectAsync(timeout.Token);
            cancellationToken.ThrowIfCancellationRequested();
            return connected;
        } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception exception) {
            logger.LogWarning(exception, "Database connection check failed");
            return false;
        }
    }
}
