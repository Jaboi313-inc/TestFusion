using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public static class SettingsValidationHelper {
    public static Dictionary<string, string> Validate(SettingsViewModel model) {
        var errors = new Dictionary<string, string>();
        if (model.Worker == null || (model.Worker.Enabled && model.Worker.IntervalMinutes is < 1 or > WorkerSettings.MaximumIntervalMinutes)) { errors["Worker.IntervalMinutes"] = "SettingsWorkerIntervalInvalid"; }
        if (model.Worker != null) {
            if (model.Worker.ManualMaxReportsPerSync < 0) { errors["Worker.ManualMaxReportsPerSync"] = "SettingsMaxReportsPerSyncInvalid"; }
            if (model.Worker.Enabled && model.Worker.AutomaticMaxReportsPerSync < 0) { errors["Worker.AutomaticMaxReportsPerSync"] = "SettingsMaxReportsPerSyncInvalid"; }
        }
        if (!TestSelectionWindow.IsValid(model.SamePartNumberGroupGapValue, model.SamePartNumberGroupGapUnit)) { errors[nameof(model.SamePartNumberGroupGapValue)] = "SettingsSelectionWindowInvalid"; }
        var resultLimitError = ResultLimitSettings.GetValidationErrorKey(model.ResultLimitSettings);
        if (resultLimitError != null) { errors[nameof(model.ResultLimitSettings)] = resultLimitError; }
        if (model.PdfMaxInjectorsPerPage is < ApplicationSettings.MinPdfInjectorsPerPage or > ApplicationSettings.MaxPdfInjectorsPerPage) { errors[nameof(model.PdfMaxInjectorsPerPage)] = "SettingsPdfMaxInjectorsPerPageRangeError"; }
        if (model.InjectorOverview == null || !model.InjectorOverview.IsValid()) { errors[nameof(model.InjectorOverview)] = "SettingsInjectorOverviewInvalid"; }
        return errors;
    }

    public static List<ResultLimitPreviewRow> GetResultLimitPreview(int currentTotal, ResultLimitSettings settings) {
        if (ResultLimitSettings.GetValidationErrorKey(settings) is { } error) { throw new ArgumentException(error, nameof(settings)); }
        currentTotal = Math.Max(0, currentTotal);
        return new[] { currentTotal, 90, 180, 260, 1001, 10000 }.Distinct().Select(total => new ResultLimitPreviewRow(total, ResultLimitOptionBuilder.Create(total, settings))).ToList();
    }
}

public sealed record ResultLimitPreviewRow(int Total, List<int> Options);
