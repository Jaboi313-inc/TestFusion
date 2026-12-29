using Microsoft.UI.Xaml;
using WinUIInput = Microsoft.UI.Xaml.Input;
using Windows.System;

namespace TestFusion.Maui;

public partial class AppShell {
    private WinUIInput.KeyboardAccelerator? _debugAccelerator;

    protected override void OnHandlerChanged() {
        base.OnHandlerChanged();

        if (Handler?.PlatformView is not UIElement view) {
            return;
        }

        var accelerator = new WinUIInput.KeyboardAccelerator {
            Key = VirtualKey.D,
            Modifiers = VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift
        };
        accelerator.Invoked += OnDebugShortcutInvoked;
        view.KeyboardAcceleratorPlacementMode = WinUIInput.KeyboardAcceleratorPlacementMode.Hidden;
        view.KeyboardAccelerators.Add(accelerator);
        _debugAccelerator = accelerator;
    }

    private async void OnDebugShortcutInvoked(WinUIInput.KeyboardAccelerator sender, WinUIInput.KeyboardAcceleratorInvokedEventArgs args) {
        args.Handled = true;
        await OpenDebugAsync();
    }

    protected override void OnHandlerChanging(HandlerChangingEventArgs args) {
        if (args.OldHandler?.PlatformView is UIElement view && _debugAccelerator is { } accelerator) {
            accelerator.Invoked -= OnDebugShortcutInvoked;
            view.KeyboardAccelerators.Remove(accelerator);
            _debugAccelerator = null;
        }

        base.OnHandlerChanging(args);
    }
}
