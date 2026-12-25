using TestFusion.Core.Models;

namespace TestFusion.Maui.ViewModels;

public sealed record ReportLimitOption(int Value, string Label);

public sealed record InjectorTableColumn(string Key, string Header);

public sealed record SelectedInjectorItem(string Label, string RemoveLabel, string RemoveSymbol, Command RemoveCommand);

public sealed class InjectorTableRow : ViewModelBase {
    private readonly Action<InjectorTableRow, bool> _requestSelection;
    private bool _isSelected;
    private bool _canSelect = true;
    private string _selectAllText = string.Empty;
    private string _selectTimeGroupText = string.Empty;

    public InjectorTableRow(TestReportModel report, IReadOnlyList<string> cells, Action<InjectorTableRow, bool> requestSelection, Action<InjectorTableRow, bool> selectGroup) {
        Report = report;
        Cells = cells;
        _requestSelection = requestSelection;
        SelectAllCommand = new Command(() => selectGroup(this, false));
        SelectTimeGroupCommand = new Command(() => selectGroup(this, true));
    }

    public TestReportModel Report { get; }
    public IReadOnlyList<string> Cells { get; }
    public Command SelectAllCommand { get; }
    public Command SelectTimeGroupCommand { get; }

    public bool IsSelected {
        get => _isSelected;
        set {
            if (_isSelected != value) {
                _requestSelection(this, value);
            }
        }
    }

    public bool CanSelect => _canSelect;
    public string SelectAllText => _selectAllText;
    public string SelectTimeGroupText => _selectTimeGroupText;
    public bool ShowSelectAll => !string.IsNullOrEmpty(SelectAllText);
    public bool ShowSelectTimeGroup => !string.IsNullOrEmpty(SelectTimeGroupText);

    public void UpdateSelection(bool selected, bool canSelect, string selectAllText, string selectTimeGroupText) {
        SetProperty(ref _isSelected, selected, nameof(IsSelected));
        SetProperty(ref _canSelect, canSelect, nameof(CanSelect));
        if (SetProperty(ref _selectAllText, selectAllText, nameof(SelectAllText))) {
            OnPropertyChanged(nameof(ShowSelectAll));
        }
        if (SetProperty(ref _selectTimeGroupText, selectTimeGroupText, nameof(SelectTimeGroupText))) {
            OnPropertyChanged(nameof(ShowSelectTimeGroup));
        }
    }
}
