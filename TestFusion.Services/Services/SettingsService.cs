using System.ComponentModel.DataAnnotations;
using TestFusion.Core.Helpers;
using static TestFusion.Core.Helpers.NavigationSettingsHelper;
using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Data;

namespace TestFusion.Services.Services;

public class SettingsService : ISettingsService {
    private readonly AppDbContext _dbContext;
    private readonly ISecretProtector _secretProtector;
    private readonly ILogger<SettingsService> _logger;

    public SettingsService(AppDbContext dbContext, ISecretProtector secretProtector, ILogger<SettingsService> logger) {
        _dbContext = dbContext;
        _secretProtector = secretProtector;
        _logger = logger;
    }

    public async Task<ApplicationSettings> GetAsync() {
        return await GetSettingsAsync();
    }

    public async Task<SettingsViewModel> GetForEditAsync() {
        var settings = await GetSettingsAsync();
        var reportCount = await _dbContext.TestReports.CountAsync();
        var email = string.IsNullOrWhiteSpace(settings.CarbonXEmailEncrypted) ? null : _secretProtector.Unprotect(settings.CarbonXEmailEncrypted);
        return SettingsMapper.ToEditModel(settings, reportCount, email);
    }

    public async Task UpdateAsync(SettingsViewModel model) {
        var errors = SettingsValidationHelper.Validate(model);
        if (errors.Count > 0) { throw new ArgumentException(errors.First().Value, nameof(model)); }
        var settings = await GetSettingsAsync();
        LogSettingChange("Automatic synchronization", settings.WorkerEnabled, model.Worker.Enabled);
        if (model.Worker.Enabled) {
            LogSettingChange("Data fetching interval (minutes)", settings.DataFetchingIntervalMinutes, model.Worker.IntervalMinutes);
            LogSettingChange("Maximum reports per automatic synchronization", settings.AutomaticMaxReportsPerSync, model.Worker.AutomaticMaxReportsPerSync);
        }
        LogSettingChange("Maximum reports per manual synchronization", settings.ManualMaxReportsPerSync, model.Worker.ManualMaxReportsPerSync);
        LogSettingChange("Group tests by base name", settings.GroupTestsByBaseName, model.GroupTestsByBaseName);
        LogSettingChange("Show fully skipped tests", settings.ShowFullySkippedTests, model.ShowFullySkippedTests);
        LogSettingChange("Show test descriptions", settings.ShowTestDescriptions, model.ShowTestDescriptions);
        LogSettingChange("Analysis validation enabled", settings.AnalysisValidationEnabled, model.AnalysisValidationEnabled);
        LogSettingChange("Analysis validation display mode", settings.AnalysisValidationDisplayMode, model.AnalysisValidationDisplayMode);
        LogSettingChange("Analysis result indicator mode", settings.AnalysisResultIndicatorMode, model.AnalysisResultIndicatorMode);
        LogSettingChange("Match customer name", settings.MatchCustomerName, model.MatchCustomerName);
        LogSettingChange("Match customer phone", settings.MatchCustomerPhone, model.MatchCustomerPhone);
        LogSettingChange("Match customer email", settings.MatchCustomerMail, model.MatchCustomerMail);
        LogSettingChange("Match customer notes", settings.MatchCustomerNotes, model.MatchCustomerNotes);
        LogSettingChange("PDF default layout mode", settings.PdfDefaultLayoutMode, model.PdfDefaultLayoutMode);
        LogSettingChange("PDF injectors per page", settings.PdfMaxInjectorsPerPage, model.PdfMaxInjectorsPerPage);
        var selectionWindowMinutes = (int)TestSelectionWindow.ToMinutes(model.SamePartNumberGroupGapValue, model.SamePartNumberGroupGapUnit);
        LogSettingChange("Same part number selection window (minutes)", settings.SamePartNumberGroupGapMinutes, selectionWindowMinutes);

        var previousOverview = InjectorOverviewSettings.FromJson(settings.InjectorOverviewSettingsJson);
        LogSettingChange("Injector action mode", previousOverview.ActionMode, model.InjectorOverview.ActionMode);
        if (!previousOverview.GetVisibleColumns().SequenceEqual(model.InjectorOverview.GetVisibleColumns())) { _logger.LogInformation("Visible injector columns changed"); }
        SettingsMapper.ApplyGeneralSettings(settings, model, selectionWindowMinutes);

        var updatedResultLimitSettingsJson = ResultLimitSettings.ToJson(model.ResultLimitSettings);
        if (settings.ResultLimitSettingsJson != updatedResultLimitSettingsJson) {
            _logger.LogInformation("Result limit settings changed");
            settings.ResultLimitSettingsJson = updatedResultLimitSettingsJson;
        }

        var navigationPages = GetNavigationPages(settings);

        foreach (var navigationPage in model.NavigationPages) {
            if (navigationPage.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase) || !navigationPages.TryGetValue(navigationPage.Key, out var current)) {
                continue;
            }

            LogNavigationChanges(navigationPage.Key, current, navigationPage.Value);
            navigationPages[navigationPage.Key] = CopyNavigationSettings(navigationPage.Value);
        }

        settings.PageNavigationSettingsJson = SerializeNavigationPages(navigationPages);

        var oldEmail = string.IsNullOrWhiteSpace(settings.CarbonXEmailEncrypted) ? null : _secretProtector.Unprotect(settings.CarbonXEmailEncrypted);
        if (!string.Equals(oldEmail, model.CarbonXEmail, StringComparison.Ordinal)) {
            _logger.LogInformation("CarbonX email setting changed. Configured: {Configured}", !string.IsNullOrWhiteSpace(model.CarbonXEmail));
        }

        settings.CarbonXEmailEncrypted = string.IsNullOrWhiteSpace(model.CarbonXEmail) ? null : _secretProtector.Protect(model.CarbonXEmail);

        if (!string.IsNullOrWhiteSpace(model.NewCarbonXPassword)) {
            _logger.LogInformation("CarbonX password setting changed");
            settings.CarbonXPasswordEncrypted = _secretProtector.Protect(model.NewCarbonXPassword);
        }

        await _dbContext.SaveChangesAsync();
        _logger.LogInformation("Application settings saved");
    }

    public async Task UpdateDebugAsync(bool showDebugInformation, Dictionary<string, PageNavigationSettings> navigationPages, DiagnosticsSettings? diagnostics = null) {
        if (diagnostics != null) { Validator.ValidateObject(diagnostics, new ValidationContext(diagnostics), true); }
        var settings = await GetSettingsAsync();
        LogSettingChange("Show debug information", settings.ShowDebugInformation, showDebugInformation);
        settings.ShowDebugInformation = showDebugInformation;

        if (diagnostics != null) { ApplyDiagnosticsSettings(settings, diagnostics); }

        var currentNavigationPages = GetNavigationPages(settings);
        foreach (var navigationPage in navigationPages) {
            if (!navigationPage.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase) || !currentNavigationPages.TryGetValue(navigationPage.Key, out var current)) {
                continue;
            }

            LogNavigationChanges(navigationPage.Key, current, navigationPage.Value);
            currentNavigationPages[navigationPage.Key] = CopyNavigationSettings(navigationPage.Value);
        }

        settings.PageNavigationSettingsJson = SerializeNavigationPages(currentNavigationPages);
        await _dbContext.SaveChangesAsync();
        _logger.LogInformation("Debug settings saved");
    }

    public async Task<PageNavigationSettings> GetPageNavigationAsync(string pageKey) {
        var navigationPages = GetNavigationPages(await GetSettingsAsync());
        return navigationPages.TryGetValue(pageKey, out var pageSettings) ? pageSettings : new PageNavigationSettings();
    }

    public async Task ResetToDefaultsAsync() {
        var settings = await GetSettingsAsync();
        var currentNavigationPages = GetNavigationPages(settings);
        var debugNavigationPages = currentNavigationPages.Where(page => page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase)).ToDictionary(page => page.Key, page => CopyNavigationSettings(page.Value), StringComparer.OrdinalIgnoreCase);
        var showDebugInformation = settings.ShowDebugInformation;

        settings.ResetToDefaults();
        settings.ShowDebugInformation = showDebugInformation;

        var defaultNavigationPages = PageNavigationDefaults.Create();
        foreach (var debugNavigationPage in debugNavigationPages) {
            defaultNavigationPages[debugNavigationPage.Key] = debugNavigationPage.Value;
        }

        settings.PageNavigationSettingsJson = SerializeNavigationPages(defaultNavigationPages);
        await _dbContext.SaveChangesAsync();
        _logger.LogInformation("Application settings reset to defaults. Worker and debug settings were preserved");
    }

    public async Task<byte[]> ExportSettingsAsync() {
        var data = SettingsBackupHelper.Export(await GetSettingsAsync());
        _logger.LogInformation("Application and debug settings exported");
        return data;
    }

    public async Task ImportSettingsAsync(Stream stream, CancellationToken cancellationToken = default) {
        var backup = await SettingsBackupHelper.ReadAsync(stream, cancellationToken);
        var settings = await GetSettingsAsync();
        SettingsBackupHelper.Apply(settings, backup);
        await _dbContext.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("Application and debug settings imported");
    }

    public async Task<CarbonXCredentials> GetCarbonXCredentialsAsync() {
        var settings = await GetSettingsAsync();
        return new CarbonXCredentials {
            Email = string.IsNullOrWhiteSpace(settings.CarbonXEmailEncrypted) ? string.Empty : _secretProtector.Unprotect(settings.CarbonXEmailEncrypted),
            Password = string.IsNullOrWhiteSpace(settings.CarbonXPasswordEncrypted) ? string.Empty : _secretProtector.Unprotect(settings.CarbonXPasswordEncrypted)
        };
    }

    private async Task<ApplicationSettings> GetSettingsAsync() {
        var settings = await _dbContext.ApplicationSettings.FirstOrDefaultAsync(x => x.Id == 1);

        if (settings != null) {
            if (string.IsNullOrWhiteSpace(settings.PageNavigationSettingsJson)) {
                settings.PageNavigationSettingsJson = SerializeNavigationPages(PageNavigationDefaults.Create());
                await _dbContext.SaveChangesAsync();
                _logger.LogInformation("Navigation settings were missing and have been initialized with defaults");
            }

            return settings;
        }

        settings = new ApplicationSettings { Id = 1, PageNavigationSettingsJson = SerializeNavigationPages(PageNavigationDefaults.Create()) };
        _dbContext.ApplicationSettings.Add(settings);
        await _dbContext.SaveChangesAsync();
        _logger.LogInformation("Application settings record created with default values");
        return settings;
    }

    private void ApplyDiagnosticsSettings(ApplicationSettings settings, DiagnosticsSettings diagnostics) {
        LogSettingChange("Worker heartbeat (seconds)", settings.WorkerHeartbeatSeconds, diagnostics.HeartbeatSeconds);
        settings.WorkerHeartbeatSeconds = diagnostics.HeartbeatSeconds;
        LogSettingChange("Log retention (days)", settings.LogRetentionDays, diagnostics.RetentionDays);
        settings.LogRetentionDays = diagnostics.RetentionDays;
        LogSettingChange("Slow request (ms)", settings.SlowRequestMs, diagnostics.RequestMs);
        settings.SlowRequestMs = diagnostics.RequestMs;
        LogSettingChange("Slow analysis (ms)", settings.SlowAnalysisMs, diagnostics.AnalysisMs);
        settings.SlowAnalysisMs = diagnostics.AnalysisMs;
        LogSettingChange("Slow PDF generation (ms)", settings.SlowPdfGenerationMs, diagnostics.PdfGenerationMs);
        settings.SlowPdfGenerationMs = diagnostics.PdfGenerationMs;
        LogSettingChange("Slow CarbonX operation (ms)", settings.SlowCarbonXMs, diagnostics.CarbonXMs);
        settings.SlowCarbonXMs = diagnostics.CarbonXMs;
        LogSettingChange("Slow synchronization (ms)", settings.SlowSynchronizationMs, diagnostics.SynchronizationMs);
        settings.SlowSynchronizationMs = diagnostics.SynchronizationMs;
    }

    private void LogSettingChange<T>(string setting, T oldValue, T newValue) {
        if (EqualityComparer<T>.Default.Equals(oldValue, newValue)) return;
        _logger.LogInformation("Setting '{Setting}' changed from {OldValue} to {NewValue}", setting, GetReadableValue(oldValue), GetReadableValue(newValue));
    }

    private void LogNavigationChanges(string pageKey, PageNavigationSettings current, PageNavigationSettings updated) {
        LogNavigationChange(pageKey, "Back to left", current.ShowBackToLeft, updated.ShowBackToLeft);
        LogNavigationChange(pageKey, "Back to top", current.ShowBackToTop, updated.ShowBackToTop);
        LogNavigationChange(pageKey, "Back to start", current.ShowBackToStart, updated.ShowBackToStart);
    }

    private void LogNavigationChange(string pageKey, string setting, bool oldValue, bool newValue) {
        if (oldValue == newValue) return;
        _logger.LogInformation("Navigation setting '{Setting}' on {Page} changed from {OldValue} to {NewValue}", setting, pageKey, GetReadableValue(oldValue), GetReadableValue(newValue));
    }

    private static object? GetReadableValue<T>(T value) {
        if (value is bool booleanValue) return booleanValue ? "enabled" : "disabled";
        return value;
    }

}
