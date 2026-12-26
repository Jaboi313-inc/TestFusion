using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using NativeWindow = Microsoft.UI.Xaml.Window;
using NativeFrameworkElement = Microsoft.UI.Xaml.FrameworkElement;
using Microsoft.UI.Xaml;
using NativePanel = Microsoft.UI.Xaml.Controls.Panel;
using NativeSolidColorBrush = Microsoft.UI.Xaml.Media.SolidColorBrush;
using WinRT.Interop;

namespace TestFusion.Maui.Platforms.Windows;

internal sealed class DesktopWindowBehavior {
    private const uint WmSize = 0x0005;
    private const uint WmSizing = 0x0214;
    private const uint WmExitSizeMove = 0x0232;
    private const uint WmCancelMode = 0x001F;
    private const uint WmDpiChanged = 0x02E0;
    private const uint WmNcDestroy = 0x0082;
    private const uint DwmUseImmersiveDarkMode = 20;
    private const uint DwmCaptionColor = 35;
    private const uint DwmTextColor = 36;
    private const uint SubclassId = 1;
    private const int LiveResizeIntervalMs = 40;

    private readonly NativeWindow _window;
    private readonly nint _handle;
    private readonly DispatcherQueueTimer _resizeTimer;
    private static readonly ConcurrentDictionary<nint, DesktopWindowBehavior> Instances = new();
    private static readonly SubclassProc Subclass = DispatchWindowMessage;
    private bool _subclassInstalled;
    private bool _closed;
    private FrozenLayout? _frozen;
    private long _lastResizeLayout;

    private DesktopWindowBehavior(NativeWindow window) {
        _window = window;
        _handle = WindowNative.GetWindowHandle(window);
        _resizeTimer = window.DispatcherQueue.CreateTimer();
        _resizeTimer.Interval = TimeSpan.FromMilliseconds(LiveResizeIntervalMs);
        _resizeTimer.IsRepeating = true;
        _resizeTimer.Tick += OnResizeTimerTick;
        _window.Closed += OnClosed;
        _window.Activated += OnActivated;
        ApplyAppearance();

        if (_handle != 0) {
            Instances[_handle] = this;
            _subclassInstalled = SetWindowSubclass(_handle, Subclass, SubclassId, 0);
            if (!_subclassInstalled) { Instances.TryRemove(_handle, out _); }
        }
    }

    internal static void Attach(NativeWindow window) => _ = new DesktopWindowBehavior(window);

    private void OnActivated(object sender, WindowActivatedEventArgs e) {
        if (_closed || e.WindowActivationState == WindowActivationState.Deactivated) { return; }
        _window.Activated -= OnActivated;
        // Apply after the native window and MAUI root have completed activation.
        _window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
            if (!_closed) { ApplyAppearance(); }
        });
    }

    private void ApplyAppearance() {
        _window.SystemBackdrop = null;
        if (_window.ExtendsContentIntoTitleBar) { _window.ExtendsContentIntoTitleBar = false; }

        if (_window.Content is NativeFrameworkElement root) {
            root.RequestedTheme = ElementTheme.Light;
            if (root is NativePanel panel) { panel.Background = new NativeSolidColorBrush(Microsoft.UI.Colors.White); }
        }

        if (AppWindowTitleBar.IsCustomizationSupported()) {
            var titleBar = _window.AppWindow.TitleBar;
            var background = global::Windows.UI.Color.FromArgb(255, 240, 240, 240);
            var foreground = global::Windows.UI.Color.FromArgb(255, 34, 34, 34);
            var inactiveForeground = global::Windows.UI.Color.FromArgb(255, 102, 102, 102);

            titleBar.BackgroundColor = background;
            titleBar.ForegroundColor = foreground;
            titleBar.InactiveBackgroundColor = background;
            titleBar.InactiveForegroundColor = inactiveForeground;
            titleBar.ButtonBackgroundColor = background;
            titleBar.ButtonForegroundColor = foreground;
            titleBar.ButtonInactiveBackgroundColor = background;
            titleBar.ButtonInactiveForegroundColor = inactiveForeground;
            titleBar.ButtonHoverBackgroundColor = global::Windows.UI.Color.FromArgb(255, 224, 224, 224);
            titleBar.ButtonHoverForegroundColor = foreground;
            titleBar.ButtonPressedBackgroundColor = global::Windows.UI.Color.FromArgb(255, 208, 208, 208);
            titleBar.ButtonPressedForegroundColor = foreground;
        }

        if (_handle != 0 && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 22000)) {
            var lightMode = 0;
            var caption = 0x00F0F0F0;
            var text = 0x00222222;
            DwmSetWindowAttribute(_handle, DwmUseImmersiveDarkMode, ref lightMode, sizeof(int));
            DwmSetWindowAttribute(_handle, DwmCaptionColor, ref caption, sizeof(int));
            DwmSetWindowAttribute(_handle, DwmTextColor, ref text, sizeof(int));
        }
    }

    private static nint DispatchWindowMessage(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data) {
        return Instances.TryGetValue(hwnd, out var behavior)
            ? behavior.OnWindowMessage(hwnd, message, wParam, lParam)
            : DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private nint OnWindowMessage(nint hwnd, uint message, nuint wParam, nint lParam) {
        try {
            switch (message) {
                case WmSizing when !_closed:
                    FreezeLayout();
                    break;
                case WmSize when !_closed && _frozen != null:
                    UpdateResizeLayout();
                    break;
                case WmExitSizeMove:
                case WmCancelMode:
                    RestoreLayout();
                    break;
                case WmDpiChanged:
                    RestoreLayout();
                    break;
                case WmNcDestroy:
                    _closed = true;
                    _frozen = null;
                    RemoveSubclass();
                    Instances.TryRemove(hwnd, out _);
                    StopResizeUpdates();
                    break;
            }
        } catch (Exception exception) {
            Debug.WriteLine($"TestFusion window resize: {exception}");
        }
        return DefSubclassProc(hwnd, message, wParam, lParam);
    }

    private void FreezeLayout() {
        if (_frozen != null) { return; }
        var page = global::Microsoft.Maui.Controls.Application.Current?.Windows
            .FirstOrDefault(window => ReferenceEquals(window.Handler?.PlatformView, _window))?.Page;
        if (page?.Handler?.PlatformView is not NativeFrameworkElement element || element.XamlRoot is not { } root
            || !double.IsFinite(element.ActualWidth) || !double.IsFinite(element.ActualHeight)
            || element.ActualWidth <= 0 || element.ActualHeight <= 0) { return; }

        var scale = root.RasterizationScale;
        if (!TryGetClientSize(scale, out var clientWidth, out var clientHeight)) { return; }
        var width = element.ActualWidth;
        var height = element.ActualHeight;
        _frozen = new FrozenLayout(element, element.Width, element.Height, element.HorizontalAlignment, element.VerticalAlignment,
            clientWidth - width, clientHeight - height, scale);
        _lastResizeLayout = Environment.TickCount64;

        // Limit live layout passes without waiting for the user to release the window.
        element.Width = width;
        element.Height = height;
        element.HorizontalAlignment = Microsoft.UI.Xaml.HorizontalAlignment.Left;
        element.VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Top;
        _resizeTimer.Start();
    }

    private bool TryGetClientSize(double scale, out double width, out double height) {
        width = height = 0;
        if (!double.IsFinite(scale) || scale <= 0 || !GetClientRect(_handle, out var rect)) { return false; }
        width = (rect.Right - rect.Left) / scale;
        height = (rect.Bottom - rect.Top) / scale;
        return double.IsFinite(width) && double.IsFinite(height) && width > 0 && height > 0;
    }

    private void OnResizeTimerTick(DispatcherQueueTimer sender, object args) {
        try {
            UpdateResizeLayout();
        } catch (Exception exception) {
            Debug.WriteLine($"TestFusion live resize: {exception}");
            StopResizeUpdates();
        }
    }

    private void UpdateResizeLayout() {
        if (_closed || _frozen is not { } frozen || Environment.TickCount64 - _lastResizeLayout < LiveResizeIntervalMs
            || frozen.Element.XamlRoot == null || !TryGetClientSize(frozen.Scale, out var clientWidth, out var clientHeight)) { return; }

        var width = Math.Max(1, clientWidth - frozen.WidthOffset);
        var height = Math.Max(1, clientHeight - frozen.HeightOffset);
        var widthChanged = Math.Abs(frozen.Element.Width - width) >= 0.5;
        var heightChanged = Math.Abs(frozen.Element.Height - height) >= 0.5;
        if (!widthChanged && !heightChanged) { return; }
        _lastResizeLayout = Environment.TickCount64;
        if (widthChanged) { frozen.Element.Width = width; }
        if (heightChanged) { frozen.Element.Height = height; }
    }

    private void StopResizeUpdates() {
        if (_resizeTimer.IsRunning) { _resizeTimer.Stop(); }
    }

    private void RestoreLayout() {
        StopResizeUpdates();
        var frozen = _frozen;
        _frozen = null;
        if (_closed || frozen == null || frozen.Element.XamlRoot == null) { return; }

        frozen.Element.Width = frozen.Width;
        frozen.Element.Height = frozen.Height;
        frozen.Element.HorizontalAlignment = frozen.Horizontal;
        frozen.Element.VerticalAlignment = frozen.Vertical;
    }

    private void OnClosed(object sender, WindowEventArgs e) {
        _closed = true;
        StopResizeUpdates();
        _frozen = null;
        _resizeTimer.Tick -= OnResizeTimerTick;
        _window.Activated -= OnActivated;
        _window.Closed -= OnClosed;
        RemoveSubclass();
    }

    private void RemoveSubclass() {
        if (!_subclassInstalled) { return; }
        if (RemoveWindowSubclass(_handle, Subclass, SubclassId)) {
            _subclassInstalled = false;
            Instances.TryRemove(_handle, out _);
        }
    }

    private sealed record FrozenLayout(NativeFrameworkElement Element, double Width, double Height, Microsoft.UI.Xaml.HorizontalAlignment Horizontal,
        Microsoft.UI.Xaml.VerticalAlignment Vertical, double WidthOffset, double HeightOffset, double Scale);

    [StructLayout(LayoutKind.Sequential)]
    private struct ClientRect {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetClientRect(nint hwnd, out ClientRect rect);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    private delegate nint SubclassProc(nint hwnd, uint message, nuint wParam, nint lParam, nuint id, nuint data);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowSubclass(nint hwnd, SubclassProc callback, nuint id, nuint data);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveWindowSubclass(nint hwnd, SubclassProc callback, nuint id);

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern nint DefSubclassProc(nint hwnd, uint message, nuint wParam, nint lParam);

    [DllImport("dwmapi.dll", ExactSpelling = true)]
    private static extern int DwmSetWindowAttribute(nint hwnd, uint attribute, ref int value, uint size);
}
