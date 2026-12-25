using TestFusion.Core.Enums;
using TestFusion.Core.Helpers;
using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class GeneralSettingsEditSessionTests {
    [Fact]
    public void HasChanges_WhenValueIsChangedAndReverted_TracksOriginalSettings() {
        var session = CreateSession();
        Assert.False(session.HasChanges);

        session.Model.ShowTestDescriptions = !session.Model.ShowTestDescriptions;
        Assert.True(session.HasChanges);
        session.Model.ShowTestDescriptions = !session.Model.ShowTestDescriptions;
        Assert.False(session.HasChanges);
    }

    [Fact]
    public void HasChanges_WhenDurationUsesEquivalentUnit_RemainsFalse() {
        var session = CreateSession();
        session.Model.SamePartNumberGroupGapValue = 168;
        session.Model.SamePartNumberGroupGapUnit = TestSelectionTimeUnit.Hours;
        Assert.False(session.HasChanges);
    }

    [Fact]
    public void Validate_WhenWorkerIsDisabled_IgnoresAutomaticSettings() {
        var session = CreateSession();
        var originalInterval = session.Model.Worker.IntervalMinutes;
        var originalLimit = session.Model.Worker.AutomaticMaxReportsPerSync;
        session.Model.Worker.IntervalMinutes = -1;
        session.Model.Worker.AutomaticMaxReportsPerSync = -1;
        Assert.Contains("Worker.IntervalMinutes", session.Validate().Keys);

        session.Model.Worker.Enabled = false;
        Assert.Empty(session.Validate());
        session.AcceptChanges();

        Assert.Equal(originalInterval, session.Model.Worker.IntervalMinutes);
        Assert.Equal(originalLimit, session.Model.Worker.AutomaticMaxReportsPerSync);
        Assert.False(session.HasChanges);

        session.Model.Worker.IntervalMinutes = -1;
        Assert.False(session.HasChanges);
        session.Model.Worker.ManualMaxReportsPerSync = -1;
        Assert.True(session.HasChanges);
        Assert.Contains("Worker.ManualMaxReportsPerSync", session.Validate().Keys);
    }

    [Theory]
    [InlineData(InjectorActionMode.Disabled)]
    [InlineData(InjectorActionMode.StickyTop)]
    [InlineData(InjectorActionMode.Draggable)]
    [InlineData(InjectorActionMode.SelectionSidebar)]
    public void HasChanges_WhenInjectorActionModeChanges_TracksTheSelectedMode(InjectorActionMode mode) {
        var session = CreateSession();
        var original = session.Model.InjectorOverview.ActionMode;

        session.Model.InjectorOverview.ActionMode = mode;
        Assert.True(session.HasChanges);
        Assert.Empty(session.Validate());

        session.Model.InjectorOverview.ActionMode = original;
        Assert.False(session.HasChanges);

        session.Model.InjectorOverview.ActionMode = mode;
        session.AcceptChanges();
        Assert.False(session.HasChanges);
        Assert.Equal(mode, session.Model.InjectorOverview.ActionMode);
    }

    [Fact]
    public void Validate_WhenNoColumnsAreVisible_ReturnsError() {
        var session = CreateSession();
        var overview = session.Model.InjectorOverview;
        overview.ShowPartNumber = false;
        overview.ShowBrand = false;
        overview.ShowType = false;
        overview.ShowDateTime = false;
        Assert.Equal("SettingsInjectorOverviewInvalid", session.Validate()[nameof(SettingsViewModel.InjectorOverview)]);
        overview.ShowSerialNumber = true;
        Assert.Empty(session.Validate());
    }

    [Fact]
    public void Validate_WhenRulesContainDuplicateThresholds_ReturnsError() {
        var session = CreateSession();
        session.Model.ResultLimitSettings.Rules.Add(new ResultLimitRule { FromTotal = 0, Step = 5 });
        Assert.True(session.HasChanges);
        Assert.Equal("SettingsResultLimitsErrorDuplicateRules", session.Validate()[nameof(SettingsViewModel.ResultLimitSettings)]);
        session.Model.ResultLimitSettings.Rules.RemoveAt(session.Model.ResultLimitSettings.Rules.Count - 1);
        Assert.False(session.HasChanges);
        Assert.Empty(session.Validate());
    }

    [Fact]
    public void AcceptChanges_WhenNewPasswordIsSaved_ClearsDraftPassword() {
        var session = CreateSession();
        session.Model.NewCarbonXPassword = "new-password";
        Assert.True(session.HasChanges);

        session.AcceptChanges();

        Assert.True(session.Model.HasCarbonXPassword);
        Assert.Null(session.Model.NewCarbonXPassword);
        Assert.False(session.HasChanges);
    }

    private static GeneralSettingsEditSession CreateSession() => new(SettingsMapper.ToEditModel(new ApplicationSettings(), 90, null));
}
