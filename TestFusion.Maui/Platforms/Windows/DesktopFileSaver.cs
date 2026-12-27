using Windows.Storage;
using Windows.Storage.Pickers;

namespace TestFusion.Maui.Platforms.Windows;

internal static class DesktopFileSaver {
    public static async Task<bool> SaveAsync(Microsoft.Maui.Controls.Window window, string fileName, byte[] data, Action? onSaving = null) {
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window platformWindow) {
            throw new InvalidOperationException("The desktop window is not available.");
        }

        var picker = new FileSavePicker {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = Path.GetFileNameWithoutExtension(fileName)
        };
        var extension = Path.GetExtension(fileName);
        picker.FileTypeChoices.Add(extension.TrimStart('.').ToUpperInvariant(), new List<string> { extension });

        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(platformWindow));

        var file = await picker.PickSaveFileAsync();
        if (file == null) { return false; }

        onSaving?.Invoke();
        await FileIO.WriteBytesAsync(file, data);
        return true;
    }
}
