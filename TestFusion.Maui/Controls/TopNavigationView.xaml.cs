using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TestFusion.Core;

namespace TestFusion.Maui.Controls;

public partial class TopNavigationView : ContentView {
    public TopNavigationView() {
        InitializeComponent();
    }

    protected override void OnHandlerChanged() {
        base.OnHandlerChanged();

        if (Handler?.MauiContext?.Services is not { } services) {
            return;
        }

        var localizer = services.GetRequiredService<IStringLocalizer<SharedResource>>();
        AppNameButton.Text = localizer["AppName"];
        SettingsButton.Text = localizer["Settings"];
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
