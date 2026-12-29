using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;

namespace TestFusion.Services.Services;

public class SyncService : ISyncService {
    private const int FetchBatchSize = 5;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SyncService> _logger;
    private readonly JSONService _jsonService;
    private readonly IRuntimeSettingsReader _runtimeSettings;
    private readonly ISynchronizationStatusService? _status;

    public SyncService(IServiceScopeFactory scopeFactory, ILogger<SyncService> logger, JSONService jsonService, IRuntimeSettingsReader runtimeSettings, ISynchronizationStatusService? status = null) {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _jsonService = jsonService;
        _runtimeSettings = runtimeSettings;
        _status = status;
    }

    public async Task<int> RunSync(CancellationToken ct = default, bool automatic = false) {
        var stopwatch = Stopwatch.StartNew();

        try {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await using var lease = await SynchronizationLease.AcquireAsync(db, _logger, ct);

            stopwatch.Restart();
            _logger.LogInformation("Synchronization started");
            var playwright = scope.ServiceProvider.GetRequiredService<IPlaywright>();

            var runtimeSettings = await _runtimeSettings.GetAsync(ct);
            var workerSettings = runtimeSettings.Worker;
            if (automatic && !workerSettings.Enabled) {
                _logger.LogInformation("Automatic synchronization skipped because it is disabled");
                return 0;
            }
            if (automatic && !runtimeSettings.HasCarbonXCredentials) {
                _logger.LogInformation("Automatic synchronization is waiting for CarbonX credentials");
                return 0;
            }

            var maxReports = automatic ? workerSettings.AutomaticMaxReportsPerSync : workerSettings.ManualMaxReportsPerSync;
            if (maxReports < 0) { throw new InvalidOperationException("The synchronization report limit cannot be negative."); }

            var allIds = await playwright.GetAllIDs();
            lease.EnsureHeld();
            var existingIds = await db.TestReports.Select(x => x.Id).ToListAsync(ct);
            var existingIdSet = existingIds.ToHashSet();
            var newIds = allIds.Distinct(StringComparer.Ordinal).Where(id => !existingIdSet.Contains(id)).ToList();
            var limitedIds = maxReports == 0 ? newIds : newIds.Take(maxReports).ToList();

            _logger.LogInformation("Synchronization found {SourceCount} reports at the source, {ExistingCount} already stored and {NewCount} new reports", allIds.Count, existingIds.Count, newIds.Count);

            if (limitedIds.Count == 0) {
                stopwatch.Stop();
                await LogCompletionAsync(0, stopwatch.ElapsedMilliseconds);
                return 0;
            }

            _logger.LogInformation("Fetching {FetchCount} of {NewCount} new reports (configured limit: {MaxReports}, 0 means unlimited)", limitedIds.Count, newIds.Count, maxReports);
            var testReports = new List<TestReportModel>();

            foreach (var batch in limitedIds.Chunk(FetchBatchSize)) {
                ct.ThrowIfCancellationRequested();
                _logger.LogDebug("Fetching report batch: {ReportIds}", string.Join(", ", batch));
                var jsonResults = await Task.WhenAll(batch.Select(id => playwright.GetDataForId(id)));

                foreach (var json in jsonResults) {
                    var testResultModel = _jsonService.ConvertToTestResultModel(json);
                    var testReport = _jsonService.ConvertToTestReportModel(testResultModel);
                    testReports.Add(testReport);
                    _logger.LogDebug("Processed report {ReportId} with part number {PartNumber}", testReport.Id, testReport.PartNumber);
                }
            }

            lease.EnsureHeld();
            db.TestReports.AddRange(testReports);
            await db.SaveChangesAsync(ct);
            stopwatch.Stop();
            await LogCompletionAsync(testReports.Count, stopwatch.ElapsedMilliseconds);
            return testReports.Count;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            stopwatch.Stop();
            using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            _logger.LogWarning("Synchronization cancelled");
            throw;
        }
        catch (Exception ex) {
            stopwatch.Stop();
            using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            _logger.LogError(ex, "Synchronization failed");
            throw;
        }
    }

    private async Task LogCompletionAsync(int storedCount, long durationMs) {
        if (_status != null) { await _status.RecordSuccessfulSyncAsync(DateTimeOffset.UtcNow); }
        var diagnostics = await _runtimeSettings.GetDiagnosticsAsync();
        using var scope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = durationMs });
        if (durationMs >= diagnostics.SynchronizationMs) _logger.LogWarning("Synchronization completed with {Count} reports stored, but took longer than expected", storedCount);
        else _logger.LogInformation("Synchronization completed with {Count} reports stored", storedCount);
    }
}
