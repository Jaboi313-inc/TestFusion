using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Maui.Configuration;

namespace TestFusion.Maui.Controls;

public partial class TopNavigationView : ContentView {
    private bool _changingLanguage;

    public TopNavigationView() {
        InitializeComponent();
        LanguagePicker.ItemsSource = DesktopLanguage.Options.ToList();
        LanguagePicker.ItemDisplayBinding = Binding.Create(static (DesktopLanguage.LanguageOption option) => option.Label);
        UpdateLanguagePicker();
        LanguagePicker.SelectedIndexChanged += OnLanguageChanged;
    }

    protected override void OnHandlerChanged() {
        base.OnHandlerChanged();

        if (Handler?.MauiContext?.Services is not { } services) {
            return;
        }

        var localizer = services.GetRequiredService<IStringLocalizer<SharedResource>>();
        AppNameButton.Text = localizer["AppName"];
        SettingsButton.Text = localizer["Settings"];
        SemanticProperties.SetDescription(LanguagePicker, localizer["DesktopLanguage"]);
    }

    private async void OnLanguageChanged(object? sender, EventArgs e) {
        if (_changingLanguage || LanguagePicker.SelectedItem is not DesktopLanguage.LanguageOption option || option.Culture == DesktopLanguage.Current) { return; }

        _changingLanguage = true;
        LanguagePicker.IsEnabled = false;
        try {
            if (Window?.Page is AppShell shell) { await shell.ChangeLanguageAsync(option.Culture); }
        } finally {
            UpdateLanguagePicker();
            LanguagePicker.IsEnabled = true;
            _changingLanguage = false;
        }
    }

    private void UpdateLanguagePicker() {
        LanguagePicker.SelectedItem = DesktopLanguage.Options.First(option => option.Culture == DesktopLanguage.Current);
    }

    private async void OnAppNameClicked(object? sender, EventArgs e) {
        if (Shell.Current is AppShell shell) {
            await shell.OnAppNameClickedAsync();
        }
    }

    private async void OnSettingsClicked(object? sender, EventArgs e) {
        if (Shell.Current is AppShell shell) {
            await shell.OpenSettingsAsync();
        }
    }
}
