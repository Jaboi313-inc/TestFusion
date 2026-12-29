using TestFusion.Core.Enums;
using TestFusion.Core.Models.ViewModels;

namespace TestFusion.Maui.ViewModels;

public sealed record PdfLayoutOption(PdfLayoutModeEnum Mode, string Label);

public sealed class PdfTestSelectionRow(PdfTestSelectionItem test, Action selectionChanged) : ViewModelBase {
    private bool _isSelected = true;
    public PdfTestSelectionItem Test { get; } = test;

    public bool IsSelected {
        get => _isSelected;
        set {
            if (SetProperty(ref _isSelected, value)) { selectionChanged(); }
        }
    }
}
