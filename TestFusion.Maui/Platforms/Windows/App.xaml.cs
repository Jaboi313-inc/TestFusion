using Microsoft.Maui;
using Microsoft.Maui.Hosting;

namespace TestFusion.Maui.WinUI;

public partial class App : MauiWinUIApplication {
    public App() {
        UnhandledException += (_, e) => System.Diagnostics.Debug.WriteLine($"Unhandled WinUI exception: {e.Exception}");
        InitializeComponent();
    }

    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();
}
