using Microsoft.Extensions.Localization;
using TestFusion.Core;

namespace TestFusion.Maui.Views;

public partial class HomePage : ContentPage {
    public HomePage(IStringLocalizer<SharedResource> localizer) {
        InitializeComponent();

        Title = localizer["SettingsInjectorOverview"];
        Heading.Text = Title;
    }
}
