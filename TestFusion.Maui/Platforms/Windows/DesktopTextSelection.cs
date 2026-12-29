using Microsoft.Maui;
using Microsoft.Maui.Handlers;
using NativeTextBlock = Microsoft.UI.Xaml.Controls.TextBlock;

namespace TestFusion.Maui.Platforms.Windows;

internal static class DesktopTextSelection {
    private static readonly BindableProperty IsSelectableProperty = BindableProperty.CreateAttached("IsSelectable", typeof(bool), typeof(DesktopTextSelection), true,
        propertyChanged: (bindable, _, value) => {
            if (bindable is Label label && label.Handler?.PlatformView is NativeTextBlock textBlock) {
                textBlock.IsTextSelectionEnabled = (bool)value;
            }
        });

    public static void Register() {
        LabelHandler.Mapper.AppendToMapping("TestFusion.SelectableText", (handler, view) => {
            if (view is Label label && handler.PlatformView is NativeTextBlock textBlock) {
                textBlock.IsTextSelectionEnabled = (bool)label.GetValue(IsSelectableProperty);
            }
        });
    }

    public static void Disable(Label label) => label.SetValue(IsSelectableProperty, false);

    public static bool HasSelectedText(Label label) => label.Handler?.PlatformView is NativeTextBlock textBlock
        && !string.IsNullOrEmpty(textBlock.SelectedText);
}
