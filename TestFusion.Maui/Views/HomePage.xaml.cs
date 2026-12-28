using Microsoft.Maui.Dispatching;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.ViewModels;
using TestFusion.Maui.Controls;

namespace TestFusion.Maui.Views;

public partial class HomePage : ContentPage {
    private readonly HomeViewModel _viewModel;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ILogger<HomePage> _logger;
    private bool _refreshPromptActive;
    private bool _missingCredentialsPromptShown;
    private bool _refreshing;
    private bool _pageActive;
    private readonly IDispatcherTimer _statusTimer;
    private CancellationTokenSource? _statusCancellation;
    private bool _statusReading;
    private bool _languageRestorePending;
    private View? _homeContent;
    private SkeletonView? _languageSkeleton;

    public HomePage(HomeViewModel viewModel, IStringLocalizer<SharedResource> localizer, ILogger<HomePage> logger) {
        _viewModel = viewModel;
        _localizer = localizer;
        _logger = logger;
        InitializeComponent();
        _statusTimer = Dispatcher.CreateTimer();
        _statusTimer.Interval = TimeSpan.FromSeconds(5);
        _statusTimer.Tick += async (_, _) => await RefreshStatusAsync();
        Loaded += (_, _) => {
            if (_pageActive && !_languageRestorePending && _homeContent == null) {
                StartStatusUpdates();
                _ = ShowMissingCredentialsIfNeededAsync();
            }
        };
        Unloaded += (_, _) => StopStatusUpdates();

        Title = viewModel.Title;
        LimitPicker.ItemDisplayBinding = Binding.Create(static (ReportLimitOption option) => option.Label);
        BindingContext = viewModel;
        SelectionActions.Attach(TableArea, viewModel);
        viewModel.PropertyChanged += (_, e) => {
            if (e.PropertyName == nameof(HomeViewModel.ShowLoadingSkeleton)) { UpdateLoadingSkeleton(); }
        };
    }

    protected override async void OnAppearing() {
        DesktopLanguage.ApplyCurrentCulture();
        base.OnAppearing();
        _pageActive = true;
        if (_languageRestorePending) {
            if (_languageSkeleton != null) { _languageSkeleton.IsVisible = true; }
            return;
        }
        await ShowHomeAsync();
    }

    internal void PrepareLanguageRestore(SkeletonLayout layout, string title) {
        _languageRestorePending = true;
        _homeContent = Content;
        _languageSkeleton = new SkeletonView { Kind = layout };
        SemanticProperties.SetDescription(_languageSkeleton, _viewModel.LoadingText);
        var heading = new Label { Text = title, Style = (Style)Application.Current!.Resources["PageHeading"] };
        var transition = new Grid { Padding = new Thickness(24, 18), RowSpacing = 14, RowDefinitions = { new RowDefinition(GridLength.Auto), new RowDefinition(GridLength.Star) } };
        transition.Children.Add(heading);
        Grid.SetRow((BindableObject)_languageSkeleton, 1);
        transition.Children.Add(_languageSkeleton);
        Content = transition;
    }

    internal async Task CompleteLanguageRestoreAsync(bool isCurrent) {
        _languageRestorePending = false;
        if (isCurrent && _pageActive) { await ShowHomeAsync(); }
    }

    private async Task ShowHomeAsync() {
        if (_homeContent is { } content) {
            if (_languageSkeleton != null) { _languageSkeleton.IsVisible = false; }
            _languageSkeleton = null;
            _homeContent = null;
            Content = content;
        }
        _viewModel.InvalidateCredentialsStatus();
        StartStatusUpdates();
        UpdateLoadingSkeleton();
        await _viewModel.ReloadAsync();
        if (_pageActive) { await InjectorTable.LoadNavigationAsync(); }
        await ShowMissingCredentialsIfNeededAsync();
    }

    protected override void OnDisappearing() {
        _pageActive = false;
        StopStatusUpdates();
        if (_languageSkeleton != null) { _languageSkeleton.IsVisible = false; }
        UpdateLoadingSkeleton();
        base.OnDisappearing();
    }

    private void StartStatusUpdates() {
        if (!_pageActive || _statusCancellation != null) { return; }
        _statusCancellation = new();
        _statusTimer.Start();
        _ = RefreshStatusAsync();
    }

    private void StopStatusUpdates() {
        _statusTimer.Stop();
        _statusCancellation?.Cancel();
        _statusCancellation?.Dispose();
        _statusCancellation = null;
    }

    private async Task RefreshStatusAsync() {
        if (_statusReading || _statusCancellation == null) { return; }
        _statusReading = true;
        try {
            await _viewModel.RefreshSynchronizationStatusAsync(_statusCancellation.Token);
        } finally { _statusReading = false; }
        await ShowMissingCredentialsIfNeededAsync();
    }

    private void UpdateLoadingSkeleton() => LoadingSkeleton.IsVisible = _pageActive && _homeContent == null && _viewModel.ShowLoadingSkeleton;

    private async Task ShowMissingCredentialsIfNeededAsync() {
        if (_viewModel.HasCarbonXCredentials == true) {
            _missingCredentialsPromptShown = false;
            return;
        }
        if (_viewModel.HasCarbonXCredentials != false || _missingCredentialsPromptShown || _refreshPromptActive ||
            !_pageActive || !IsLoaded || Handler == null || _languageRestorePending || _homeContent != null ||
            !_viewModel.HasLoaded || _viewModel.IsBusy) { return; }

        _missingCredentialsPromptShown = true;
        _refreshPromptActive = true;
        try {
            if (await DisplayAlertAsync(_localizer["CarbonXCredentialsMissingTitle"], _localizer["CarbonXCredentialsMissingMessage"],
                _localizer["PageTitleSettings"], _localizer["ButtonCancel"]) && _pageActive && Shell.Current is AppShell shell) {
                await shell.OpenSettingsAsync(focusCarbonX: true);
            }
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Could not show the missing CarbonX credentials prompt");
        } finally { _refreshPromptActive = false; }
    }

    private async void OnRefreshClicked(object? sender, EventArgs e) {
        if (!_pageActive || _refreshPromptActive || _refreshing || !_viewModel.CanRefresh) { return; }
        _refreshing = true;
        try {
            await _viewModel.RefreshAsync(ShowMissingCredentialsIfNeededAsync);
        } catch (Exception exception) {
            _logger.LogWarning(exception, "Could not complete the refresh");
        } finally { _refreshing = false; }
    }

    private async void OnRetryConnectionClicked(object? sender, EventArgs e) {
        if (!_pageActive) { return; }
        await _viewModel.RetryConnectionAsync();
        if (_pageActive && IsLoaded && Handler != null) {
            await RefreshStatusAsync();
            if (_pageActive && IsLoaded && Handler != null) { await InjectorTable.LoadNavigationAsync(); }
        }
    }

    private async void OnLimitChanged(object? sender, EventArgs e) {
        if (_pageActive && !_languageRestorePending && _homeContent == null && sender is Picker { SelectedItem: ReportLimitOption option }) {
            await _viewModel.ChangeLimitAsync(option.Value);
        }
    }
}
