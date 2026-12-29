using System.Numerics;
using Microsoft.UI.Composition;
using Microsoft.UI.Xaml.Hosting;
using CompositionVisual = Microsoft.UI.Composition.Visual;
using NativeElement = Microsoft.UI.Xaml.FrameworkElement;
using NativeScrollViewer = Microsoft.UI.Xaml.Controls.ScrollViewer;

namespace TestFusion.Maui.Platforms.Windows;

internal sealed class StickyScrollComposition {
    private readonly Dictionary<View, (bool Horizontal, bool Vertical)> _targets = [];
    private readonly Dictionary<View, (NativeElement Element, CompositionVisual Visual)> _active = [];
    private ScrollView? _scroll;
    private NativeScrollViewer? _nativeScroll;
    private CompositionPropertySet? _scrollProperties;
    private ExpressionAnimation? _horizontal;
    private ExpressionAnimation? _vertical;
    private ExpressionAnimation? _both;

    public void Attach(ScrollView scroll, IEnumerable<View> headers, IEnumerable<View> firstColumn) {
        Clear();
        _scroll = scroll;
        foreach (var header in headers) { _targets[header] = (false, true); }
        foreach (var cell in firstColumn) { _targets[cell] = (true, _targets.ContainsKey(cell)); }

        _scroll.HandlerChanged += OnScrollChanged;
        _scroll.Loaded += OnScrollChanged;
        _scroll.Unloaded += OnScrollUnloaded;
        foreach (var target in _targets.Keys) {
            target.HandlerChanged += OnTargetChanged;
            target.Loaded += OnTargetChanged;
        }

        AttachSource();
    }

    private void OnScrollChanged(object? sender, EventArgs e) => AttachSource();

    private void OnScrollUnloaded(object? sender, EventArgs e) => StopAnimations();

    private void AttachSource() {
        if (_scroll?.Handler?.PlatformView is not NativeScrollViewer { IsLoaded: true } nativeScroll) {
            StopAnimations();
            return;
        }

        if (!ReferenceEquals(_nativeScroll, nativeScroll) || _scrollProperties == null) {
            StopAnimations();
            _nativeScroll = nativeScroll;
            _scrollProperties = ElementCompositionPreview.GetScrollViewerManipulationPropertySet(nativeScroll);
            _horizontal = CreateAnimation(_scrollProperties, "Vector3(-scroll.Translation.X, 0, 0)");
            _vertical = CreateAnimation(_scrollProperties, "Vector3(0, -scroll.Translation.Y, 0)");
            _both = CreateAnimation(_scrollProperties, "Vector3(-scroll.Translation.X, -scroll.Translation.Y, 0)");
        }

        foreach (var target in _targets.Keys) { AttachTarget(target); }
    }

    private static ExpressionAnimation CreateAnimation(CompositionPropertySet scrollProperties, string expression) {
        var animation = scrollProperties.Compositor.CreateExpressionAnimation(expression);
        animation.SetReferenceParameter("scroll", scrollProperties);
        return animation;
    }

    private void OnTargetChanged(object? sender, EventArgs e) {
        if (sender is View target) { AttachTarget(target); }
    }

    private void AttachTarget(View target) {
        var handler = target.Handler as IViewHandler;
        var element = (handler?.HasContainer == true ? handler.ContainerView : handler?.PlatformView) as NativeElement;

        if (_active.TryGetValue(target, out var current)) {
            if (ReferenceEquals(current.Element, element)) { return; }
            StopAnimation(current.Element, current.Visual);
            _active.Remove(target);
        }

        if (_scrollProperties == null || element is not { IsLoaded: true } || !_targets.TryGetValue(target, out var axes)) { return; }

        var animation = axes.Horizontal ? (axes.Vertical ? _both : _horizontal) : _vertical;
        if (animation == null) { return; }

        // Use the compositor's live scroll position, not delayed UI-thread scroll events.
        ElementCompositionPreview.SetIsTranslationEnabled(element, true);
        var visual = ElementCompositionPreview.GetElementVisual(element);
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        visual.StartAnimation("Translation", animation);
        _active[target] = (element, visual);
    }

    public void Clear() {
        if (_scroll != null) {
            _scroll.HandlerChanged -= OnScrollChanged;
            _scroll.Loaded -= OnScrollChanged;
            _scroll.Unloaded -= OnScrollUnloaded;
        }

        foreach (var target in _targets.Keys) {
            target.HandlerChanged -= OnTargetChanged;
            target.Loaded -= OnTargetChanged;
        }

        StopAnimations();
        _targets.Clear();
        _scroll = null;
    }

    private void StopAnimations() {
        foreach (var active in _active.Values) { StopAnimation(active.Element, active.Visual); }
        _active.Clear();
        _nativeScroll = null;
        _horizontal = _vertical = _both = null;
        _scrollProperties = null;
    }

    private static void StopAnimation(NativeElement element, CompositionVisual visual) {
        visual.StopAnimation("Translation");
        visual.Properties.InsertVector3("Translation", Vector3.Zero);
        ElementCompositionPreview.SetIsTranslationEnabled(element, false);
    }
}
