using System.ComponentModel;
using TestFusion.Core.Enums;
using TestFusion.Maui.Platforms.Windows;
using TestFusion.Maui.ViewModels;

namespace TestFusion.Maui.Controls;

public partial class InjectorSelectionActionsView : ContentView {
    private Grid? _host;
    private HomeViewModel? _viewModel;
    private DraggableOverlay? _drag;

    public InjectorSelectionActionsView() {
        InitializeComponent();
        DesktopTextSelection.Disable(DragHandle);
    }

    internal void Attach(Grid host, HomeViewModel viewModel) {
        _host = host;
        _viewModel = viewModel;
        _drag = new DraggableOverlay(host, this, DragHandle, "TestFusion.InjectorPanelPosition");
        host.SizeChanged += (_, _) => { if (host.IsLoaded && host.Handler != null) { UpdateLayout(); } };
        host.Loaded += (_, _) => UpdateLayout();
        viewModel.PropertyChanged += OnViewModelChanged;
        UpdateLayout();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e) {
        if (_host?.IsLoaded == true && _host.Handler != null &&
            e.PropertyName is (nameof(HomeViewModel.ActionMode) or nameof(HomeViewModel.SelectedCount) or nameof(HomeViewModel.IsBusy))) {
            UpdateLayout();
        }
    }

    private void UpdateLayout() {
        if (_host == null || _viewModel == null) { return; }
        var mode = _viewModel.ActionMode;
        var isSidebar = mode == InjectorActionMode.SelectionSidebar;
        var isDraggable = mode == InjectorActionMode.Draggable;
        var floating = isSidebar || isDraggable || mode == InjectorActionMode.FloatingBottom;
        var minimumHeight = (isSidebar ? 240 : isDraggable ? 260 : 220) + (_host.Width < 480 ? 60 : 0);
        var visible = floating && _viewModel.SelectedCount > 0 && !_viewModel.IsBusy
            && _host.Width >= 360 && _host.Height >= minimumHeight;

        if (!visible) {
            _drag?.SetEnabled(false);
            IsVisible = false;
            return;
        }

        WidthRequest = Math.Min(isSidebar ? 640 : 480, _host.Width - 24);
        VerticalOptions = isSidebar ? LayoutOptions.Start : LayoutOptions.End;
        // Leave the bottom-right navigation arrows accessible in the initial position.
        Margin = isSidebar ? new Thickness(8, 8, 12, 8) : new Thickness(8, 8, 12, 66);
        DragHandle.IsVisible = ResetPosition.IsVisible = isDraggable;
        SelectedList.IsVisible = isSidebar;
        if (isSidebar) {
            SelectedList.HeightRequest = Math.Min(_viewModel.SelectedCount * 38d, Math.Min(200, _host.Height - 175));
        }

        IsVisible = true;
        _drag?.SetEnabled(isDraggable);
    }

    private void OnResetPosition(object? sender, EventArgs e) => _drag?.ResetPosition();
}
