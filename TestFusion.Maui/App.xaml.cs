using Microsoft.Extensions.DependencyInjection;
using TestFusion.Maui.Views;

namespace TestFusion.Maui;

public partial class App : Application {
    private readonly IServiceProvider _services;

    public App(IServiceProvider services) {
        InitializeComponent();
        _services = services;
    }

    protected override Window CreateWindow(IActivationState? activationState) {
        return new Window(_services.GetRequiredService<MainPage>()) {
            Title = "TestFusion",
            Width = 1200,
            Height = 800
        };
    }
}
