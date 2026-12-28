using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Tests.Helpers;

internal sealed class TestRuntimeSettingsReader : IRuntimeSettingsReader {
    private RuntimeSettings _settings = new(new WorkerSettings(), new DiagnosticsSettings()) { HasCarbonXCredentials = true };
    private int _readFailed;
    public RuntimeSettings Settings { get => Volatile.Read(ref _settings); set => Volatile.Write(ref _settings, value); }
    public bool ReadFailed { get => Volatile.Read(ref _readFailed) != 0; set => Volatile.Write(ref _readFailed, value ? 1 : 0); }

    public Task<RuntimeSettings> GetAsync(CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        return ReadFailed ? Task.FromException<RuntimeSettings>(new InvalidOperationException("Settings unavailable")) : Task.FromResult(Settings);
    }

    public Task<DiagnosticsSettings> GetDiagnosticsAsync(CancellationToken cancellationToken = default) {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(Settings.Diagnostics);
    }
}
