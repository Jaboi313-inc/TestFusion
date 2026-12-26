using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using TestFusion.Services.Services;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.Views;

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
        DesktopLanguage.ApplyCurrentCulture();
        var window = new Window(_services.GetRequiredService<AppShell>()) {
            Title = "TestFusion",
            Width = 1200,
            Height = 800,
            MinimumWidth = 900,
            MinimumHeight = 600
        };
        var retention = _services.GetRequiredService<LogRetentionService>();
        window.Created += async (_, _) => {
            try { await retention.StartAsync(CancellationToken.None); }
            catch (Exception exception) { _services.GetRequiredService<ILogger<App>>().LogWarning(exception, "Could not start desktop log retention"); }
        };
        window.Destroying += (_, _) => retention.Dispose();
        return window;
    }

    internal AppShell ChangeLanguage(Window window, string culture, string? targetRoute) {
        var previous = DesktopLanguage.Current;
        if (previous == culture && window.Page is AppShell current) { return current; }

        try {
            DesktopLanguage.Apply(culture);
            var shell = _services.GetRequiredService<AppShell>();
            if (targetRoute != null) { shell.PrepareLanguageRestore(_services.GetRequiredService<HomePage>(), targetRoute); }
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
