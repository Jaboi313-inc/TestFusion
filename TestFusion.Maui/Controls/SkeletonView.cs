using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;

namespace TestFusion.Maui.Controls;

public enum SkeletonLayout {
    Reports,
    Analysis,
    Settings,
    Debug,
    Logs,
    Json,
    JsonCode
}

public sealed class SkeletonView : ContentView {
    public static readonly BindableProperty KindProperty = BindableProperty.Create(nameof(Kind), typeof(SkeletonLayout), typeof(SkeletonView), SkeletonLayout.Reports,
        propertyChanged: (bindable, _, _) => ((SkeletonView)bindable).Invalidate());
    public static readonly BindableProperty ColumnCountProperty = BindableProperty.Create(nameof(ColumnCount), typeof(int), typeof(SkeletonView), 4,
        propertyChanged: (bindable, _, _) => ((SkeletonView)bindable).Invalidate());

    private IDispatcherTimer? _timer;
    private GraphicsView? _graphics;
    private bool _loaded;

    public SkeletonView() {
        InputTransparent = true;
        HorizontalOptions = LayoutOptions.Fill;
        VerticalOptions = LayoutOptions.Fill;
        Loaded += (_, _) => { _loaded = true; UpdateAnimation(); };
        Unloaded += (_, _) => { _loaded = false; UpdateAnimation(); };
    }

    public SkeletonLayout Kind {
        get => (SkeletonLayout)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public int ColumnCount {
        get => (int)GetValue(ColumnCountProperty);
        set => SetValue(ColumnCountProperty, value);
    }

    protected override void OnPropertyChanged(string? propertyName = null) {
        base.OnPropertyChanged(propertyName);
        if (propertyName == nameof(IsVisible)) { UpdateAnimation(); }
    }

    protected override void OnHandlerChanging(HandlerChangingEventArgs args) {
        if (args.OldHandler != null) {
            _loaded = false;
            StopAnimation();
        }
        base.OnHandlerChanging(args);
    }

    private void UpdateAnimation() {
        if (!_loaded || !IsVisible || Handler == null) {
            StopAnimation();
            return;
        }

        if (_timer != null) { return; }
        if (_graphics == null) {
            _graphics = new GraphicsView { Drawable = new SkeletonDrawable(this), InputTransparent = true };
            if (Kind == SkeletonLayout.JsonCode) { _graphics.BackgroundColor = Color.FromArgb("#1E1E1E"); }
            else { _graphics.SetAppThemeColor(BackgroundColorProperty, Colors.White, Color.FromArgb("#202020")); }
            Content = _graphics;
        }
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromMilliseconds(50);
        _timer.Tick += OnTick;
        _timer.Start();
        Invalidate();
    }

    private void StopAnimation() {
        if (_timer == null) { return; }
        _timer.Stop();
        _timer.Tick -= OnTick;
        _timer = null;
    }

    private void Invalidate() {
        if (_loaded && IsVisible && Handler != null && _graphics?.Handler != null) { _graphics.Invalidate(); }
    }

    private void OnTick(object? sender, EventArgs e) {
        if (_timer != null) { Invalidate(); }
    }

    private sealed class SkeletonDrawable(SkeletonView view) : IDrawable {
        public void Draw(ICanvas canvas, RectF dirtyRect) {
            var width = dirtyRect.Width;
            var height = dirtyRect.Height;
            if (width <= 0 || height <= 0) { return; }

            var dark = Application.Current?.RequestedTheme == AppTheme.Dark;
            var phase = (1 + Math.Cos(Environment.TickCount64 % 1600 / 1600d * Math.PI * 2)) / 2;
            var shade = dark ? (int)(68 + 12 * phase) : (int)(220 + 15 * phase);
            var placeholder = Color.FromRgb(shade, shade, shade);
            var background = Color.FromArgb(dark ? "#202020" : "#FFFFFF");
            var surface = Color.FromArgb(dark ? "#2B2B2B" : "#F5F5F5");
            var border = Color.FromArgb(dark ? "#454545" : "#E1E1E1");

            void Fill(Color color, float x, float y, float w, float h, float radius = 0) {
                w = Math.Min(w, width - x);
                h = Math.Min(h, height - y);
                if (w <= 0 || h <= 0) { return; }
                canvas.FillColor = color;
                if (radius > 0) { canvas.FillRoundedRectangle(x, y, w, h, Math.Min(radius, Math.Min(w, h) / 2)); }
                else { canvas.FillRectangle(x, y, w, h); }
            }

            void Bar(float x, float y, float w, float h = 12) => Fill(placeholder, x, y, w, h, 4);

            Fill(background, 0, 0, width, height);
            switch (view.Kind) {
                case SkeletonLayout.Analysis:
                    DrawAnalysis();
                    break;
                case SkeletonLayout.Settings:
                    DrawSettings();
                    break;
                case SkeletonLayout.Debug:
                    DrawCards();
                    break;
                case SkeletonLayout.Logs:
                    DrawLogs();
                    break;
                case SkeletonLayout.Json:
                    for (var i = 0; 12 + i * 24 < height; i++) {
                        Bar(12 + i % 3 * 12, 12 + i * 24, Math.Min(width - 48, 180 + i % 5 * 28));
                    }
                    break;
                case SkeletonLayout.JsonCode:
                    DrawJsonCode();
                    break;
                default:
                    DrawReports();
                    break;
            }

            void DrawJsonCode() {
                Fill(Color.FromArgb("#1E1E1E"), 0, 0, width, height, 4);
                var codeShade = (int)(65 + 18 * phase);
                var codePlaceholder = Color.FromRgb(codeShade, codeShade, codeShade);
                float[] lineWidths = [.08f, .52f, .34f, .62f, .40f, .57f, .25f, .70f, .45f, .30f, .53f, .37f];
                for (var i = 0; 10 + i * 14 + 8 <= height - 8; i++) {
                    var x = 10 + (i == 0 ? 0 : 1 + i % 4) * 9;
                    var availableWidth = Math.Min(460, width - x - 10);
                    Fill(codePlaceholder, x, 10 + i * 14, availableWidth * lineWidths[i % lineWidths.Length], 8, 3);
                }
            }

            void DrawReports() {
                var selectionWidth = Math.Min(210, width * .25f);
                var count = view.ColumnCount > 0 ? view.ColumnCount : 4;
                var columnWidth = Math.Max(90, (width - selectionWidth) / count);
                Fill(surface, 0, 0, width, 44);
                Bar(10, 12, Math.Min(120, selectionWidth - 20), 20);
                for (var i = 0; i < count && selectionWidth + i * columnWidth < width; i++) {
                    Bar(selectionWidth + i * columnWidth + 10, 15, Math.Min(100, columnWidth - 20));
                }
                for (var y = 44; y < height; y += 44) {
                    if ((y / 44) % 2 == 0) { Fill(surface, 0, y, width, 44); }
                    Bar(12, y + 12, 18, 18);
                    for (var i = 0; i < count && selectionWidth + i * columnWidth < width; i++) {
                        Bar(selectionWidth + i * columnWidth + 10, y + 16, Math.Min(columnWidth - 20, 72 + (i + y / 44) % 4 * 19));
                    }
                    Fill(border, 0, y + 43, width, 1);
                }
            }

            void DrawLogs() {
                Fill(surface, 0, 0, width, 36);
                Bar(10, 12, 100);
                Bar(width * .24f, 12, 100);
                Bar(width * .48f, 12, 120);
                for (var y = 36; y < height; y += 72) {
                    if ((y / 72) % 2 == 0) { Fill(surface, 0, y, width, 72); }
                    Bar(10, y + 12, Math.Min(120, width * .20f));
                    Bar(width * .24f, y + 12, Math.Min(140, width * .20f));
                    Bar(width * .48f, y + 12, Math.Min(340, width * .48f));
                    Bar(width * .48f, y + 36, Math.Min(220, width * .48f));
                    Fill(border, 0, y + 71, width, 1);
                }
            }

            void DrawAnalysis() {
                var firstWidth = Math.Min(260, width);
                var count = Math.Max(1, view.ColumnCount);
                var tableWidth = Math.Min(width, firstWidth + count * 210f);
                Fill(surface, 0, 0, tableWidth, 156);
                for (var i = 0; i <= count; i++) {
                    var x = i == 0 ? 0 : firstWidth + (i - 1) * 210;
                    if (x >= tableWidth) { break; }
                    var w = i == 0 ? firstWidth : 210;
                    Bar(x + 12, 14, Math.Min(100, w - 24));
                    Bar(x + 12, 38, Math.Min(150, w - 24));
                    Bar(x + 12, 60, Math.Min(80, w - 24));
                    Bar(x + 12, 103, Math.Min(138, w - 24));
                    Bar(x + 12, 128, Math.Min(70, w - 24));
                    if (i > 0) { Fill(border, x, 0, 1, height); }
                }
                Fill(border, 0, 90, tableWidth, 1);
                Fill(border, 0, 155, tableWidth, 1);
                for (var y = 156; y < height; y += 144) {
                    Fill(surface, 0, y, tableWidth, 42);
                    Bar(12, y + 15, Math.Min(110, firstWidth - 24));
                    for (var i = 0; i <= count; i++) {
                        var x = i == 0 ? 0 : firstWidth + (i - 1) * 210;
                        if (x >= tableWidth) { break; }
                        var w = i == 0 ? firstWidth : 210;
                        for (var line = 0; line < 3; line++) {
                            Bar(x + 12, y + 57 + line * 23, Math.Min(w - 24, 90 + (i + line) % 3 * 20));
                        }
                        if (i > 0) { Fill(border, x, y, 1, 144); }
                    }
                    Fill(border, 0, y + 143, tableWidth, 1);
                }
            }

            void DrawSettings() {
                var x = 0f;
                var y = 0f;
                if (width >= 832) {
                    Fill(surface, 0, 0, 208, 260, 8);
                    for (var item = 0; item < 6; item++) { Bar(16, 20 + item * 37, 130 + item % 2 * 35); }
                    x = 226;
                } else {
                    Fill(surface, 0, 0, width, 42, 8);
                    for (var item = 0; item < 5; item++) { Bar(12 + item * 126, 14, 108); }
                    y = 58;
                }
                DrawCards(x, y);
            }

            void DrawCards(float x = 0, float startY = 0) {
                for (var y = startY; y < height; y += 222) {
                    var w = width - x;
                    Fill(border, x, y, w, 206, 8);
                    Fill(surface, x + 1, y + 1, w - 2, 204, 7);
                    Bar(x + 18, y + 18, Math.Min(190, w - 36), 18);
                    Bar(x + 18, y + 48, Math.Min(470, w - 36));
                    for (var item = 0; item < 3; item++) {
                        var lineY = y + 81 + item * 37;
                        Bar(x + 18, lineY, 18, 18);
                        Bar(x + 48, lineY + 2, Math.Min(220 + item * 24, w - 66));
                    }
                }
            }
        }
    }
}
