using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Maui.Controls;
using TestFusion.Maui.Configuration;
using TestFusion.Maui.Platforms.Windows;

namespace TestFusion.Maui.Views;

public partial class DebugPage {
    private string _savedSettings = string.Empty;
    private Button? _saveSettings;
    private Label? _settingsValidation;

    private void BuildSettings() {
        SettingsSection.Children.Clear();
        HeadingFor(SettingsSection, "Settings", "DebugSettingsDescription");

        var display = Block(SettingsSection);
        AddCheck(display, "DebugShowDebugInformation", _model.ShowDebugInformation, value => {
            _model.ShowDebugInformation = value;
            SettingsEdited();
        }, "DebugShowDebugInformationDescription");

        var navigation = Block(SettingsSection);
        HeadingFor(navigation, "DebugNavigationButtons", "DebugNavigationButtonsDescription", 16);
        foreach (var page in _model.NavigationPages) {
            navigation.Children.Add(new NavigationOptionsView(page.Key, page.Value, _localizer, SettingsEdited));
        }
        ApplyNavigationSettings();

        var diagnostics = Block(SettingsSection);
        HeadingFor(diagnostics, "DebugRuntimeSettings", null, 16);
        diagnostics.Children.Add(TextLabel(T("DebugRuntimeSettingsDescription"), color: Color.FromArgb("#666666")));
        var settings = _model.Diagnostics;
        var general = DurationGroup("DebugRuntimeGeneral");
        DurationField(general, "DebugHeartbeat", settings.HeartbeatSeconds, DurationUnit.Seconds, DiagnosticsSettings.MaximumHeartbeatSeconds, value => settings.HeartbeatSeconds = value);
        DurationField(general, "DebugRetention", settings.RetentionDays, DurationUnit.Days, DiagnosticsSettings.MaximumRetentionDays, value => settings.RetentionDays = value);
        var thresholds = DurationGroup("DebugRuntimeThresholds");
        DurationField(thresholds, "DebugSlowRequest", settings.RequestMs, DurationUnit.Milliseconds, DiagnosticsSettings.MaximumThresholdMs, value => settings.RequestMs = value);
        DurationField(thresholds, "DebugSlowAnalysis", settings.AnalysisMs, DurationUnit.Milliseconds, DiagnosticsSettings.MaximumThresholdMs, value => settings.AnalysisMs = value);
        DurationField(thresholds, "DebugSlowPdf", settings.PdfGenerationMs, DurationUnit.Milliseconds, DiagnosticsSettings.MaximumThresholdMs, value => settings.PdfGenerationMs = value);
        DurationField(thresholds, "DebugSlowCarbonX", settings.CarbonXMs, DurationUnit.Milliseconds, DiagnosticsSettings.MaximumThresholdMs, value => settings.CarbonXMs = value);
        DurationField(thresholds, "DebugSlowSync", settings.SynchronizationMs, DurationUnit.Milliseconds, DiagnosticsSettings.MaximumThresholdMs, value => settings.SynchronizationMs = value);
        diagnostics.Children.Add(new AdaptiveColumns(400, 2, 420, general, thresholds) { ColumnSpacing = 24, RowSpacing = 20 });
        _settingsValidation = TextLabel(string.Empty, color: Error);
        _settingsValidation.IsVisible = false;
        SettingsSection.Children.Add(_settingsValidation);
        _saveSettings = ButtonFor("ButtonSave", SaveSettingsAsync, "PrimaryButton");
        _saveSettings.HorizontalOptions = LayoutOptions.Start;
        SettingsSection.Children.Add(_saveSettings);
        _savedSettings = SettingsSnapshot();
        SettingsEdited();
    }

    private void AddCheck(VerticalStackLayout parent, string key, bool current, Action<bool> update, string? descriptionKey = null) {
        var checkbox = new TestFusion.Maui.Controls.CompactCheckBox { IsChecked = current };
        SemanticProperties.SetDescription(checkbox, T(key));
        checkbox.CheckedChanged += (_, e) => { if (CanUpdateView) { update(e.Value); } };
        var label = TextLabel(T(key), true);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => { if (CanUpdateView && !DesktopTextSelection.HasSelectedText(label)) { checkbox.IsChecked = !checkbox.IsChecked; } };
        label.GestureRecognizers.Add(tap);
        var row = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 6 };
        row.Children.Add(checkbox);
        var text = new VerticalStackLayout { Spacing = 3 };
        text.Children.Add(label);
        if (descriptionKey != null) { text.Children.Add(TextLabel(Sentence(descriptionKey), color: Color.FromArgb("#666666"))); }
        Grid.SetColumn(text, 1);
        row.Children.Add(text);
        parent.Children.Add(row);
    }

    private VerticalStackLayout DurationGroup(string key) {
        var group = new VerticalStackLayout { Spacing = 9, VerticalOptions = LayoutOptions.Start };
        group.Children.Add(TextLabel(T(key), true));
        group.Children.Add(DurationRow(new Label(),
            TextLabel(T("SettingsSelectionWindowValue"), true, Color.FromArgb("#666666")),
            TextLabel(T("SettingsSelectionWindowUnit"), true, Color.FromArgb("#666666"))));
        return group;
    }

    private static Grid DurationRow(View label, View number, View unit) {
        var row = new Grid {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(new GridLength(88)), new ColumnDefinition(new GridLength(128)) },
            ColumnSpacing = 10
        };
        View[] cells = [label, number, unit];
        for (var index = 0; index < cells.Length; index++) {
            Grid.SetColumn(cells[index], index);
            row.Children.Add(cells[index]);
        }
        return row;
    }

    private void DurationField(VerticalStackLayout parent, string key, int baseValue, DurationUnit baseUnit, int maximum, Action<int> update) {
        var selection = DurationSelection.ToDisplay(baseValue, baseUnit, maximum);
        var units = DurationSelection.GetOptions(baseUnit, maximum).Select(option => option.Unit).ToArray();
        var entry = new Entry { Text = selection.Value.ToString(DesktopLanguage.Culture), Keyboard = Keyboard.Numeric };
        var picker = new Picker { ItemsSource = units.Select(unit => T("Time" + unit)).ToArray(), SelectedIndex = Array.IndexOf(units, selection.Unit) };
        SemanticProperties.SetDescription(entry, T(key) + " " + T("SettingsSelectionWindowValue"));
        SemanticProperties.SetDescription(picker, T(key) + " " + T("SettingsSelectionWindowUnit"));

        void Changed() {
            if (!CanUpdateView) { return; }
            var converted = 0;
            var valid = int.TryParse(entry.Text, NumberStyles.Integer, DesktopLanguage.Culture, out var value) &&
                picker.SelectedIndex >= 0 && picker.SelectedIndex < units.Length &&
                new DurationSelection(value, units[picker.SelectedIndex]).TryToBaseValue(baseUnit, maximum, out converted);
            update(valid ? converted : 0);
            SettingsEdited();
        }

        entry.TextChanged += (_, _) => Changed();
        picker.SelectedIndexChanged += (_, _) => { if (picker.IsLoaded && picker.SelectedIndex >= 0) { Changed(); } };
        parent.Children.Add(DurationRow(TextLabel(T(key)), entry, picker));
    }

    private string SettingsSnapshot() => JsonSerializer.Serialize(new { _model.ShowDebugInformation, _model.NavigationPages, _model.Diagnostics });

    private void SettingsEdited() {
        if (!CanUpdateView || _saveSettings == null || _settingsValidation == null) { return; }
        var errors = new List<ValidationResult>();
        var valid = Validator.TryValidateObject(_model.Diagnostics, new ValidationContext(_model.Diagnostics), errors, true);
        _settingsValidation.Text = string.Join(Environment.NewLine, errors.Select(error => T(error.ErrorMessage ?? "SettingsSaveFailed")).Distinct());
        _settingsValidation.IsVisible = !valid;
        _saveSettings.IsEnabled = valid && SettingsSnapshot() != _savedSettings;
    }

    private Task SaveSettingsAsync() => RunAsync(async services => {
        var settings = services.GetRequiredService<ISettingsService>();
        await settings.UpdateDebugAsync(_model.ShowDebugInformation, _model.NavigationPages, _model.Diagnostics);
        if (!CanUpdateView) { return; }
        _savedSettings = SettingsSnapshot();
        SettingsEdited();
        ApplyNavigationSettings();
        SetMessage(Sentence("DebugSettingsSaved"));
    }, "SettingsSaveFailed");

    private void ApplyNavigationSettings() {
        var settings = _model.NavigationPages.GetValueOrDefault("Debug/Index") ?? new PageNavigationSettings { ShowBackToTop = true };
        FloatingNavigation.Attach(DebugScroll, new PageNavigationSettings {
            ShowBackToLeft = settings.ShowBackToLeft,
            ShowBackToTop = settings.ShowBackToTop,
            ShowBackToStart = settings.ShowBackToStart
        }, _localizer);
    }
}
