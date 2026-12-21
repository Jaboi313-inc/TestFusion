using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace TestFusion.Maui;

public partial class App : Application {
    private readonly IServiceProvider _services;

    public App(IServiceProvider services) {
        ConfigureCulture();
        InitializeComponent();
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState) {
        return new Window(_services.GetRequiredService<AppShell>()) {
            Title = "TestFusion",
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
