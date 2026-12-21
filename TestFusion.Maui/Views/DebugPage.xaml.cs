using Microsoft.Extensions.Localization;
using TestFusion.Core;

namespace TestFusion.Maui.Views;

public partial class DebugPage : ContentPage {
    public DebugPage(IStringLocalizer<SharedResource> localizer) {
        InitializeComponent();

        Title = localizer["PageTitleDebug"];
        Heading.Text = Title;
        BackButton.Text = localizer["ButtonBack"];
    }

    private async void OnBackClicked(object? sender, EventArgs e) {
        if (Shell.Current is AppShell shell) {
            await shell.GoBackAsync(this);
        }
    }
}
