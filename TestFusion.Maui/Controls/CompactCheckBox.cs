namespace TestFusion.Maui.Controls;

public sealed class CompactCheckBox : CheckBox {
    public CompactCheckBox() {
        WidthRequest = 32;
        MinimumWidthRequest = 0;
        HeightRequest = 32;
        HorizontalOptions = LayoutOptions.Start;
        VerticalOptions = LayoutOptions.Start;
    }

    protected override void OnHandlerChanged() {
        base.OnHandlerChanged();
        if (Handler?.PlatformView is Microsoft.UI.Xaml.Controls.CheckBox checkBox) {
            checkBox.MinWidth = 0;
            checkBox.Padding = new Microsoft.UI.Xaml.Thickness(0);
        }
    }
}
