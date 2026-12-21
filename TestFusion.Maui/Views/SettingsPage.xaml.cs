using Microsoft.Extensions.Localization;
using TestFusion.Core;

namespace TestFusion.Maui.Views;

public partial class SettingsPage : ContentPage {
    public SettingsPage(IStringLocalizer<SharedResource> localizer) {
        InitializeComponent();

        Title = localizer["PageTitleSettings"];
        Heading.Text = Title;
    }
}
