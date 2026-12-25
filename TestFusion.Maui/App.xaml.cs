using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TestFusion.Services.Services;
using TestFusion.Maui.Configuration;

namespace TestFusion.Maui;

public partial class App : Application {
    private readonly IServiceProvider _services;

    public App(IServiceProvider services) {
        _services = services;
        DesktopLanguage.Initialize(services.GetRequiredService<ILogger<App>>());
        InitializeComponent();
        UserAppTheme = AppTheme.Light;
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

    internal AppShell ChangeLanguage(Window window, string culture) {
        var previous = DesktopLanguage.Current;
        if (previous == culture && window.Page is AppShell current) { return current; }

        try {
            DesktopLanguage.Apply(culture);
            var shell = _services.GetRequiredService<AppShell>();
            DesktopLanguage.Save(culture);
            window.Page = shell;
            return shell;
        } catch {
            DesktopLanguage.Apply(previous);
            try { DesktopLanguage.Save(previous); }
            catch (Exception exception) { _services.GetRequiredService<ILogger<App>>().LogWarning(exception, "Could not restore the previous desktop language preference"); }
            throw;
        }
    }
}
