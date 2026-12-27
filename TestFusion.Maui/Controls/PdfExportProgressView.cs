using System.Diagnostics;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Dispatching;

namespace TestFusion.Maui.Controls;

public sealed class PdfExportProgressView : ContentView {
    public static readonly BindableProperty MessageProperty = BindableProperty.Create(nameof(Message), typeof(string), typeof(PdfExportProgressView), string.Empty,
        propertyChanged: (bindable, _, _) => ((PdfExportProgressView)bindable).UpdateMessage());

    private readonly Label _message = new() { VerticalOptions = LayoutOptions.Center, FontSize = 14 };
    private readonly Label _duration = new() { VerticalOptions = LayoutOptions.Center, FontSize = 13 };
    private readonly ActivityIndicator _spinner = new() { WidthRequest = 18, HeightRequest = 18, VerticalOptions = LayoutOptions.Center };
    private readonly Stopwatch _elapsed = new();
    private IDispatcherTimer? _timer;
    private bool _loaded;

    public PdfExportProgressView() {
        IsVisible = false;
        InputTransparent = true;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Start;

        _message.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#333333"), Color.FromArgb("#F5F5F5"));
        _duration.SetAppThemeColor(Label.TextColorProperty, Color.FromArgb("#666666"), Color.FromArgb("#C5C5C5"));
        _spinner.Color = Color.FromArgb("#218838");

        var row = new HorizontalStackLayout { Spacing = 10, Children = { _spinner, _message, _duration } };
        var border = new Border { StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(6) }, Padding = new Thickness(12, 8), Content = row };
        border.SetAppThemeColor(BackgroundColorProperty, Colors.White, Color.FromArgb("#242424"));
        border.SetAppTheme<Brush>(Border.StrokeProperty, new SolidColorBrush(Color.FromArgb("#D8D8D8")), new SolidColorBrush(Color.FromArgb("#4B4B4B")));
        Content = border;

        Loaded += (_, _) => { _loaded = true; UpdateTimer(); };
        Unloaded += (_, _) => { _loaded = false; StopTimer(); };
    }

    public string Message {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    private void UpdateMessage() {
        _message.Text = Message;
        var active = !string.IsNullOrEmpty(Message);
        if (active && !_elapsed.IsRunning) { _elapsed.Restart(); }
        else if (!active) { _elapsed.Reset(); }
        IsVisible = active;
        _spinner.IsRunning = active;
        UpdateTimer();
    }

    private void UpdateTimer() {
        if (!_loaded || !IsVisible || Handler == null) { StopTimer(); return; }
        UpdateDuration();
        if (_timer != null) { return; }
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += OnTick;
        _timer.Start();
    }

    private void OnTick(object? sender, EventArgs e) {
        if (_loaded && IsVisible && Handler != null) { UpdateDuration(); }
        else { StopTimer(); }
    }

    private void UpdateDuration() {
        var elapsed = _elapsed.Elapsed;
        _duration.Text = elapsed.TotalHours >= 1 ? (int)elapsed.TotalHours + ":" + elapsed.ToString(@"mm\:ss") : elapsed.ToString(@"mm\:ss");
    }

    private void StopTimer() {
        if (_timer == null) { return; }
        _timer.Stop();
        _timer.Tick -= OnTick;
        _timer = null;
    }

    protected override void OnHandlerChanging(HandlerChangingEventArgs args) {
        if (args.OldHandler != null) {
            _loaded = false;
            StopTimer();
        }
        base.OnHandlerChanging(args);
    }
}
