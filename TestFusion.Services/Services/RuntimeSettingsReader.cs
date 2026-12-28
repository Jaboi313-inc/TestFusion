using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;

namespace TestFusion.Services.Services;

public sealed class RuntimeSettingsReader(IServiceScopeFactory scopeFactory, ILogger<RuntimeSettingsReader> logger) : IRuntimeSettingsReader, IDisposable {
    private readonly SemaphoreSlim _lock = new(1, 1);
    private RuntimeSettings? _cached;
    private DateTimeOffset _expiresAt;
    private DateTimeOffset _retryAfter;
    private Exception? _lastReadFailure;
    private bool _diagnosticsReadFailed;

    public async Task<RuntimeSettings> GetAsync(CancellationToken cancellationToken = default) {
        await _lock.WaitAsync(cancellationToken);
        try {
            if (_cached != null && DateTimeOffset.UtcNow < _expiresAt) { return _cached; }
            if (_lastReadFailure != null && DateTimeOffset.UtcNow < _retryAfter) { throw new InvalidOperationException("Runtime settings are temporarily unavailable", _lastReadFailure); }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(5));

            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var settings = await db.ApplicationSettings.AsNoTracking().Where(x => x.Id == 1)
                .Select(x => new RuntimeSettings(
                    new WorkerSettings { Enabled = x.WorkerEnabled, IntervalMinutes = x.DataFetchingIntervalMinutes, ManualMaxReportsPerSync = x.ManualMaxReportsPerSync, AutomaticMaxReportsPerSync = x.AutomaticMaxReportsPerSync },
                    new DiagnosticsSettings {
                        HeartbeatSeconds = x.WorkerHeartbeatSeconds,
                        RetentionDays = x.LogRetentionDays,
                        RequestMs = x.SlowRequestMs,
                        AnalysisMs = x.SlowAnalysisMs,
                        PdfGenerationMs = x.SlowPdfGenerationMs,
                        CarbonXMs = x.SlowCarbonXMs,
                        SynchronizationMs = x.SlowSynchronizationMs
                    }) {
                    HasCarbonXCredentials = x.CarbonXEmailEncrypted != null && x.CarbonXEmailEncrypted != "" &&
                        x.CarbonXPasswordEncrypted != null && x.CarbonXPasswordEncrypted != ""
                }).SingleOrDefaultAsync(timeout.Token);

            _cached = settings ?? new RuntimeSettings(new WorkerSettings(), new DiagnosticsSettings());
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(1);
            _lastReadFailure = null;
            return _cached;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) {
            if (_lastReadFailure == null || DateTimeOffset.UtcNow >= _retryAfter) {
                _lastReadFailure = ex;
                _retryAfter = DateTimeOffset.UtcNow.AddSeconds(5);
            }
            throw;
        }
        finally { _lock.Release(); }
    }

    public async Task<DiagnosticsSettings> GetDiagnosticsAsync(CancellationToken cancellationToken = default) {
        try {
            var settings = await GetAsync(cancellationToken);
            _diagnosticsReadFailed = false;
            return settings.Diagnostics;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (Exception ex) {
            if (!_diagnosticsReadFailed) { logger.LogWarning(ex, "Unable to read diagnostics settings; using the last known values or defaults"); }
            _diagnosticsReadFailed = true;
            return _cached?.Diagnostics ?? new DiagnosticsSettings();
        }
    }

    public void Dispose() => _lock.Dispose();
}
