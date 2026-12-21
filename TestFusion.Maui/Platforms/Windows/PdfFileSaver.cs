using Windows.Storage;
using Windows.Storage.Pickers;

namespace TestFusion.Maui.Platforms.Windows;

internal static class PdfFileSaver {
    public static async Task<bool> SaveAsync(Microsoft.Maui.Controls.Window window, string fileName, byte[] pdf) {
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window platformWindow) {
            throw new InvalidOperationException("The desktop window is not available.");
        }

        var picker = new FileSavePicker {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
            SuggestedFileName = Path.GetFileNameWithoutExtension(fileName)
        };
        picker.FileTypeChoices.Add("PDF", new List<string> { ".pdf" });

        WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(platformWindow));

        var file = await picker.PickSaveFileAsync();
        if (file == null) { return false; }

        await FileIO.WriteBytesAsync(file, pdf);
        return true;
    }
}
