using TestFusion.Core.Models;

namespace TestFusion.Core.Interfaces;

public interface IRuntimeSettingsReader {
    Task<RuntimeSettings> GetAsync(CancellationToken cancellationToken = default);
    Task<DiagnosticsSettings> GetDiagnosticsAsync(CancellationToken cancellationToken = default);
}
