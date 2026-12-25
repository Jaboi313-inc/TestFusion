using System.Data;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using TestFusion.Data;

namespace TestFusion.Services.Services;

internal sealed class SynchronizationLease : IAsyncDisposable {
    private const long LockKey = 0x54465553594E4301L;
    private static readonly SemaphoreSlim LocalGate = new(1, 1);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(1);
    private readonly AppDbContext _db;
    private readonly ILogger _logger;
    private bool _connectionOpened;
    private int _backendProcessId;
    private bool _lockMayBeHeld;
    private bool _disposed;

    private SynchronizationLease(AppDbContext db, ILogger logger) {
        _db = db;
        _logger = logger;
    }

    public static async Task<SynchronizationLease> AcquireAsync(AppDbContext db, ILogger logger, CancellationToken cancellationToken) {
        if (!await LocalGate.WaitAsync(0, cancellationToken)) {
            logger.LogInformation("Waiting for another synchronization in this application to complete");
            await LocalGate.WaitAsync(cancellationToken);
        }

        var lease = new SynchronizationLease(db, logger);
        try {
            if (db.Database.IsNpgsql()) {
                // Advisory locks belong to a physical PostgreSQL session. Closing this
                // dedicated connection must release the lock even after cancellation.
                var configuredConnection = db.Database.GetConnectionString() ?? throw new InvalidOperationException("The PostgreSQL connection string is missing");
                var connectionString = new NpgsqlConnectionStringBuilder(configuredConnection) { Pooling = false };
                connectionString.Remove("Multiplexing");
                db.Database.SetConnectionString(connectionString.ConnectionString);
                await db.Database.OpenConnectionAsync(cancellationToken);
                lease._connectionOpened = true;
                lease._backendProcessId = ((NpgsqlConnection)db.Database.GetDbConnection()).ProcessID;

                if (!await lease.TryLockAsync(cancellationToken)) {
                    logger.LogInformation("Waiting for another synchronization using this database to complete");
                    do { await Task.Delay(RetryInterval, cancellationToken); }
                    while (!await lease.TryLockAsync(cancellationToken));
                }
            }

            return lease;
        } catch {
            await lease.DisposeAsync();
            throw;
        }
    }

    private async Task<bool> TryLockAsync(CancellationToken cancellationToken) {
        _lockMayBeHeld = true;
        _lockMayBeHeld = await ExecuteAsync("SELECT pg_try_advisory_lock(@key)", cancellationToken);
        return _lockMayBeHeld;
    }

    private async Task<bool> ExecuteAsync(string sql, CancellationToken cancellationToken) {
        await using var command = _db.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 5;

        var parameter = command.CreateParameter();
        parameter.ParameterName = "key";
        parameter.DbType = DbType.Int64;
        parameter.Value = LockKey;
        command.Parameters.Add(parameter);

        return await command.ExecuteScalarAsync(cancellationToken) is true;
    }

    public void EnsureHeld() {
        if (_connectionOpened && (_db.Database.GetDbConnection() is not NpgsqlConnection { State: ConnectionState.Open } connection || connection.ProcessID != _backendProcessId)) {
            throw new InvalidOperationException("The locked PostgreSQL synchronization connection was lost");
        }
    }

    public async ValueTask DisposeAsync() {
        if (_disposed) { return; }
        _disposed = true;

        try {
            if (_connectionOpened) {
                try {
                    if (_lockMayBeHeld && _db.Database.GetDbConnection().State == ConnectionState.Open) {
                        await ExecuteAsync("SELECT pg_advisory_unlock(@key)", CancellationToken.None);
                    }
                } catch (Exception exception) {
                    _logger.LogWarning(exception, "Could not explicitly release the database synchronization lock");
                } finally {
                    try { await _db.Database.CloseConnectionAsync(); }
                    catch (Exception exception) { _logger.LogWarning(exception, "Could not close the synchronization database connection"); }
                }
            }
        } finally {
            LocalGate.Release();
        }
    }
}
