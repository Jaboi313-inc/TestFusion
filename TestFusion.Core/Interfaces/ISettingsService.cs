using TestFusion.Core.Models;

namespace TestFusion.Core.Interfaces;

public interface ISettingsService
{
    Task<ApplicationSettings> GetAsync();
    Task<SettingsViewModel> GetForEditAsync();
    Task UpdateAsync(SettingsViewModel model);
    Task UpdateDebugAsync(bool showDebugInformation, Dictionary<string, PageNavigationSettings> navigationPages, DiagnosticsSettings? diagnostics = null);
    Task<PageNavigationSettings> GetPageNavigationAsync(string pageKey);
    Task ResetToDefaultsAsync();
    Task<byte[]> ExportSettingsAsync();
    Task ImportSettingsAsync(Stream stream, CancellationToken cancellationToken = default);
    Task<CarbonXCredentials> GetCarbonXCredentialsAsync();
}
