using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Maui.Controls;

public sealed class FloatingNavigationView : HorizontalStackLayout {
    private readonly Button _left;
    private readonly Button _top;
    private readonly Button _start;
    private ScrollView? _scroll;
    private CollectionView? _collection;
    private double _x;
    private double _y;
    private PageNavigationSettings _settings = new();

    public FloatingNavigationView() {
        Spacing = 6;
        HorizontalOptions = LayoutOptions.End;
        VerticalOptions = LayoutOptions.End;
        Margin = new Thickness(0, 0, 12, 12);
        _left = CreateButton("←", async () => { if (_scroll is { } scroll) { await scroll.ScrollToAsync(0, scroll.ScrollY, true); } });
        _top = CreateButton("↑", async () => {
            if (_scroll is { } scroll) { await scroll.ScrollToAsync(scroll.ScrollX, 0, true); }
            else if (_collection?.ItemsSource?.Cast<object>().Any() == true) { _collection.ScrollTo(0, position: ScrollToPosition.Start, animate: true); }
        });
        _start = CreateButton("↖", async () => { if (_scroll is { } scroll) { await scroll.ScrollToAsync(0, 0, true); } });
        Children.Add(_left);
        Children.Add(_top);
        Children.Add(_start);
        UpdateVisibility();
    }

    public async Task AttachAsync(ScrollView scroll, string key) {
        if (scroll.Handler?.MauiContext?.Services is not { } services) { return; }
        var settings = await ReadSettingsAsync(services, key);
        Attach(scroll, settings, services.GetRequiredService<IStringLocalizer<SharedResource>>());
    }

    public async Task AttachAsync(CollectionView collection, string key) {
        if (collection.Handler?.MauiContext?.Services is not { } services) { return; }
        var settings = await ReadSettingsAsync(services, key);
        if (_collection != collection) {
            Detach();
            _collection = collection;
            _x = _y = 0;
            _collection.Scrolled += OnCollectionScrolled;
        }
        ApplySettings(settings, services.GetRequiredService<IStringLocalizer<SharedResource>>());
    }

    private static async Task<PageNavigationSettings> ReadSettingsAsync(IServiceProvider services, string key) {
        try {
            await using var scope = services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<ISettingsService>().GetPageNavigationAsync(key);
        } catch (Exception exception) {
            services.GetRequiredService<ILogger<FloatingNavigationView>>().LogWarning(exception, "Could not load navigation settings for {Page}", key);
            return PageNavigationDefaults.Create().GetValueOrDefault(key) ?? new PageNavigationSettings();
        }
    }

    public void Attach(ScrollView scroll, PageNavigationSettings settings, IStringLocalizer<SharedResource> localizer) {
        if (_scroll != scroll) {
            Detach();
            _scroll = scroll;
            _scroll.Scrolled += OnScrolled;
        }
        _x = scroll.ScrollX;
        _y = scroll.ScrollY;
        ApplySettings(settings, localizer);
    }

    private void ApplySettings(PageNavigationSettings settings, IStringLocalizer<SharedResource> localizer) {
        _settings = settings;
        SemanticProperties.SetDescription(_left, localizer["DebugNavigationLeft"]);
        SemanticProperties.SetDescription(_top, localizer["DebugNavigationTop"]);
        SemanticProperties.SetDescription(_start, localizer["DebugNavigationTopLeft"]);
        UpdateVisibility();
    }

    internal void Detach() {
        if (_scroll != null) { _scroll.Scrolled -= OnScrolled; }
        if (_collection != null) { _collection.Scrolled -= OnCollectionScrolled; }
        _scroll = null;
        _collection = null;
    }

    private void UpdateVisibility() {
        var visible = _settings.GetVisibleButtons(_scroll == null ? 0 : _x, _y);
        _left.IsVisible = visible.Left;
        _top.IsVisible = visible.Top;
        _start.IsVisible = visible.Start;
        IsVisible = _left.IsVisible || _top.IsVisible || _start.IsVisible;
    }

    private void OnScrolled(object? sender, ScrolledEventArgs e) {
        if (!IsLoaded || _scroll == null || !ReferenceEquals(sender, _scroll)) { return; }
        _x = e.ScrollX;
        _y = e.ScrollY;
        UpdateVisibility();
    }

    private void OnCollectionScrolled(object? sender, ItemsViewScrolledEventArgs e) {
        if (!IsLoaded || _collection == null || !ReferenceEquals(sender, _collection)) { return; }
        _y = e.VerticalOffset;
        UpdateVisibility();
    }

    private static Button CreateButton(string symbol, Func<Task> click) {
        var button = new Button { Text = symbol, FontSize = 21, WidthRequest = 46, HeightRequest = 46, Padding = 0 };
        button.Clicked += async (_, _) => await click();
        return button;
    }
}
