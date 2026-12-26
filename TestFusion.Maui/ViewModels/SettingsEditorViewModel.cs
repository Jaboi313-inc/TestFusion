using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Maui.Configuration;

namespace TestFusion.Maui.ViewModels;

public sealed class SettingsEditorViewModel {
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<SettingsEditorViewModel> _logger;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public SettingsEditorViewModel(IServiceScopeFactory scopeFactory, ILogger<SettingsEditorViewModel> logger, IStringLocalizer<SharedResource> localizer) {
        _scopeFactory = scopeFactory;
        _logger = logger;
        _localizer = localizer;
    }

    public GeneralSettingsEditSession? Session { get; private set; }
    public bool IsBusy { get; private set; }
    public bool IsLoading { get; private set; }
    public string Message { get; private set; } = string.Empty;
    public bool HasError { get; private set; }
    public event EventHandler? StateChanged;

    public Task<bool> LoadAsync() => ExecuteAsync(async service => {
        await LoadSessionAsync(service);
        return true;
    }, "SettingsLoadFailed", loading: true);

    public async Task<bool> SaveAsync() {
        if (IsBusy || Session is not { } session || !session.HasChanges || session.Validate().Count != 0) { return false; }
        return await ExecuteAsync(async service => {
            await service.UpdateAsync(session.Model);
            session.AcceptChanges();
            Message = _localizer["SettingsSaved"].Value + _localizer["SymbolDot"].Value;
            return true;
        }, "SettingsSaveFailed");
    }

    public Task<bool> ResetAsync() => ExecuteAsync(async service => {
        await service.ResetToDefaultsAsync();
        Session = null;
        await LoadSessionAsync(service);
        Message = _localizer["SettingsDefaultsRestored"].Value + _localizer["SymbolDot"].Value;
        return true;
    }, "SettingsResetFailed");

    public void NotifyEdited() {
        Message = string.Empty;
        HasError = false;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task LoadSessionAsync(ISettingsService service) {
        var model = await service.GetForEditAsync();
        model.NavigationPages = model.NavigationPages.Where(page => !page.Key.StartsWith("Debug/", StringComparison.OrdinalIgnoreCase)).ToDictionary(page => page.Key, page => page.Value, StringComparer.OrdinalIgnoreCase);
        Session = new GeneralSettingsEditSession(model);
    }

    private async Task<bool> ExecuteAsync(Func<ISettingsService, Task<bool>> operation, string errorKey, bool loading = false) {
        DesktopLanguage.ApplyCurrentCulture();
        if (IsBusy) { return false; }
        IsBusy = true;
        IsLoading = loading;
        Message = string.Empty;
        HasError = false;
        StateChanged?.Invoke(this, EventArgs.Empty);

        try {
            await using var scope = _scopeFactory.CreateAsyncScope();
            return await operation(scope.ServiceProvider.GetRequiredService<ISettingsService>());
        } catch (Exception exception) {
            _logger.LogError(exception, "Failed to process desktop settings operation {Operation}", errorKey);
            Message = _localizer[errorKey];
            HasError = true;
            return false;
        } finally {
            IsLoading = false;
            IsBusy = false;
            StateChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
