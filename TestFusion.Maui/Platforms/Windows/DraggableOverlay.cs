using Microsoft.Maui.Graphics;
using Microsoft.Maui.Storage;
using NativeElement = Microsoft.UI.Xaml.UIElement;
using Microsoft.UI.Xaml.Input;

namespace TestFusion.Maui.Platforms.Windows;

internal sealed class DraggableOverlay {
    private readonly VisualElement _host;
    private readonly VisualElement _overlay;
    private readonly VisualElement _handle;
    private readonly string _preferenceKey;
    private NativeElement? _nativeHandle;
    private Point? _position;
    private Point _grabOffset;
    private uint? _pointerId;
    private bool _enabled;
    private bool _positionQueued;

    public DraggableOverlay(VisualElement host, VisualElement overlay, VisualElement handle, string preferenceKey) {
        _host = host;
        _overlay = overlay;
        _handle = handle;
        _preferenceKey = preferenceKey;
        _position = ReadPosition();

        _handle.HandlerChanged += (_, _) => AttachHandle();
        _handle.Loaded += (_, _) => AttachHandle();
        _handle.Unloaded += (_, _) => DetachHandle();
        _host.SizeChanged += (_, _) => QueuePosition();
        _overlay.SizeChanged += (_, _) => QueuePosition();
        _overlay.Loaded += (_, _) => QueuePosition();
        AttachHandle();
    }

    public void SetEnabled(bool enabled) {
        if (_enabled != enabled) {
            _enabled = enabled;
            if (!enabled) {
                EndDrag();
                _overlay.TranslationX = _overlay.TranslationY = 0;
            }
        }
        if (enabled) { QueuePosition(); }
    }

    public void ResetPosition() {
        EndDrag();
        _position = null;
        _overlay.TranslationX = _overlay.TranslationY = 0;
        SavePosition();
    }

    private void AttachHandle() {
        var handle = _handle.Handler?.PlatformView as NativeElement;
        if (ReferenceEquals(handle, _nativeHandle)) { return; }
        DetachHandle();
        _nativeHandle = handle;
        if (handle == null) { return; }
        handle.PointerPressed += OnPointerPressed;
        handle.PointerMoved += OnPointerMoved;
        handle.PointerReleased += OnPointerEnded;
        handle.PointerCanceled += OnPointerEnded;
        handle.PointerCaptureLost += OnPointerEnded;
    }

    private void DetachHandle() {
        if (_nativeHandle == null) { return; }
        EndDrag();
        _nativeHandle.PointerPressed -= OnPointerPressed;
        _nativeHandle.PointerMoved -= OnPointerMoved;
        _nativeHandle.PointerReleased -= OnPointerEnded;
        _nativeHandle.PointerCanceled -= OnPointerEnded;
        _nativeHandle.PointerCaptureLost -= OnPointerEnded;
        _nativeHandle = null;
    }

    private void OnPointerPressed(object sender, PointerRoutedEventArgs e) {
        if (!_enabled || !_overlay.IsVisible || _pointerId.HasValue || _nativeHandle == null
            || _host.Handler?.PlatformView is not NativeElement host) { return; }

        var point = e.GetCurrentPoint(host);
        if (!point.Properties.IsLeftButtonPressed || !_nativeHandle.CapturePointer(e.Pointer)) { return; }
        _pointerId = e.Pointer.PointerId;
        _grabOffset = new Point(point.Position.X - _overlay.X - _overlay.TranslationX,
            point.Position.Y - _overlay.Y - _overlay.TranslationY);
        e.Handled = true;
    }

    private void OnPointerMoved(object sender, PointerRoutedEventArgs e) {
        if (_pointerId != e.Pointer.PointerId || _host.Handler?.PlatformView is not NativeElement host) { return; }
        var point = e.GetCurrentPoint(host).Position;
        _position = ClampPosition(new Point(point.X - _grabOffset.X, point.Y - _grabOffset.Y));
        ApplyPosition();
        e.Handled = true;
    }

    private void OnPointerEnded(object sender, PointerRoutedEventArgs e) {
        if (_pointerId != e.Pointer.PointerId) { return; }
        EndDrag();
        e.Handled = true;
    }

    private void EndDrag() {
        if (!_pointerId.HasValue) { return; }
        _pointerId = null;
        _nativeHandle?.ReleasePointerCaptures();
        SavePosition();
    }

    private void QueuePosition() {
        if (!_enabled || _positionQueued || !_overlay.IsLoaded || _overlay.Handler == null) { return; }
        _positionQueued = true;
        if (!_overlay.Dispatcher.Dispatch(() => {
            _positionQueued = false;
            ApplyPosition();
        })) { _positionQueued = false; }
    }

    private void ApplyPosition() {
        if (!_enabled || !_overlay.IsLoaded || _overlay.Handler == null || !_overlay.IsVisible || _overlay.Width <= 0 || _overlay.Height <= 0
            || _host.Width <= 0 || _host.Height <= 0) { return; }

        if (_position is not { } position) {
            _overlay.TranslationX = _overlay.TranslationY = 0;
            return;
        }

        var clamped = ClampPosition(position);
        _overlay.TranslationX = clamped.X - _overlay.X;
        _overlay.TranslationY = clamped.Y - _overlay.Y;
    }

    private Point ClampPosition(Point position) {
        const double margin = 8;
        var maxX = Math.Max(0, _host.Width - _overlay.Width);
        var maxY = Math.Max(0, _host.Height - _overlay.Height);
        return new Point(
            Math.Clamp(position.X, Math.Min(margin, maxX / 2), Math.Max(maxX - margin, maxX / 2)),
            Math.Clamp(position.Y, Math.Min(margin, maxY / 2), Math.Max(maxY - margin, maxY / 2)));
    }

    private Point? ReadPosition() {
        try {
            var x = Preferences.Default.Get(_preferenceKey + ".X", double.NaN);
            var y = Preferences.Default.Get(_preferenceKey + ".Y", double.NaN);
            return double.IsFinite(x) && double.IsFinite(y) ? new Point(x, y) : null;
        } catch { return null; }
    }

    private void SavePosition() {
        try {
            if (_position is { } position) {
                Preferences.Default.Set(_preferenceKey + ".X", position.X);
                Preferences.Default.Set(_preferenceKey + ".Y", position.Y);
            } else {
                Preferences.Default.Remove(_preferenceKey + ".X");
                Preferences.Default.Remove(_preferenceKey + ".Y");
            }
        } catch { }
    }
}
