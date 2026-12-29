using System.Text.Json;
using TestFusion.Core.Helpers;

namespace TestFusion.Core.Models;

public sealed class GeneralSettingsEditSession {
    private string _savedState;
    private int _savedWorkerInterval;
    private int _savedAutomaticLimit;

    public GeneralSettingsEditSession(SettingsViewModel model) {
        Model = model;
        _savedState = CreateSnapshot();
        _savedWorkerInterval = model.Worker.IntervalMinutes;
        _savedAutomaticLimit = model.Worker.AutomaticMaxReportsPerSync;
    }

    public SettingsViewModel Model { get; }
    public bool HasChanges => !string.IsNullOrWhiteSpace(Model.NewCarbonXPassword) || CreateSnapshot() != _savedState;
    public Dictionary<string, string> Validate() => SettingsValidationHelper.Validate(Model);

    public void AcceptChanges() {
        if (Model.Worker.Enabled) {
            _savedWorkerInterval = Model.Worker.IntervalMinutes;
            _savedAutomaticLimit = Model.Worker.AutomaticMaxReportsPerSync;
        } else {
            Model.Worker.IntervalMinutes = _savedWorkerInterval;
            Model.Worker.AutomaticMaxReportsPerSync = _savedAutomaticLimit;
        }

        Model.HasCarbonXPassword |= !string.IsNullOrWhiteSpace(Model.NewCarbonXPassword);
        Model.NewCarbonXPassword = null;
        _savedState = CreateSnapshot();
    }

    private string CreateSnapshot() => JsonSerializer.Serialize(new {
        Model.Worker.Enabled,
        IntervalMinutes = Model.Worker.Enabled ? Model.Worker.IntervalMinutes : 0,
        Model.Worker.ManualMaxReportsPerSync,
        AutomaticMaxReportsPerSync = Model.Worker.Enabled ? Model.Worker.AutomaticMaxReportsPerSync : 0,
        Model.GroupTestsByBaseName,
        Model.ShowFullySkippedTests,
        Model.ShowTestDescriptions,
        Model.AnalysisValidationEnabled,
        Model.AnalysisValidationDisplayMode,
        Model.AnalysisResultIndicatorMode,
        Model.MatchCustomerName,
        Model.MatchCustomerPhone,
        Model.MatchCustomerMail,
        Model.MatchCustomerNotes,
        Model.PdfDefaultLayoutMode,
        Model.PdfMaxInjectorsPerPage,
        SelectionWindowMinutes = TestSelectionWindow.ToMinutes(Model.SamePartNumberGroupGapValue, Model.SamePartNumberGroupGapUnit),
        Model.InjectorOverview,
        Model.ResultLimitSettings,
        NavigationPages = Model.NavigationPages.OrderBy(page => page.Key, StringComparer.Ordinal),
        CarbonXEmail = string.IsNullOrWhiteSpace(Model.CarbonXEmail) ? null : Model.CarbonXEmail
    });
}
