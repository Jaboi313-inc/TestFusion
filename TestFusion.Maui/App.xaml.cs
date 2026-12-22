using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace TestFusion.Maui;

public partial class App : Application {
    private readonly IServiceProvider _services;

    public App(IServiceProvider services) {
        ConfigureCulture();
        InitializeComponent();
        UserAppTheme = AppTheme.Light;
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState) {
        var titleBar = new TitleBar { Title = "TestFusion" };
        titleBar.SetAppThemeColor(TitleBar.BackgroundColorProperty, (Color)Resources["NavigationBackground"], (Color)Resources["NavigationBackgroundDark"]);
        titleBar.SetAppThemeColor(TitleBar.ForegroundColorProperty, (Color)Resources["TextPrimary"], (Color)Resources["TextPrimaryDark"]);

        return new Window(_services.GetRequiredService<AppShell>()) {
            Title = "TestFusion",
            TitleBar = titleBar,
            Width = 1200,
            Height = 800
        };
    }

    private static void ConfigureCulture() {
        var culture = CultureInfo.GetCultureInfo(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "nl" ? "nl-NL" : "en-US");

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
