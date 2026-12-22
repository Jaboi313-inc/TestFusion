using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TestFusion.Services.Services;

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

        var window = new Window(_services.GetRequiredService<AppShell>()) {
            Title = "TestFusion",
            TitleBar = titleBar,
            Width = 1200,
            Height = 800
        };
        var retention = _services.GetRequiredService<LogRetentionService>();
        window.Created += async (_, _) => {
            try { await retention.StartAsync(CancellationToken.None); }
            catch (Exception exception) { _services.GetRequiredService<ILogger<App>>().LogWarning(exception, "Could not start desktop log retention"); }
        };
        window.Destroying += (_, _) => retention.Dispose();
        return window;
    }

    private static void ConfigureCulture() {
        var culture = CultureInfo.GetCultureInfo(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "nl" ? "nl-NL" : "en-US");

        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
