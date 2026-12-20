using TestFusion.Core.Enums;
using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class InjectorOverviewSettingsTests {
    [Fact]
    public void Defaults_ShowExistingColumns() {
        var settings = InjectorOverviewSettings.FromJson(null);
        Assert.Equal(InjectorActionMode.FloatingBottom, settings.ActionMode);
        Assert.Equal(new[] { "partnumber", "brand", "type", "datetime" }, settings.GetVisibleColumns().Select(x => x.Key));
    }

    [Theory]
    [InlineData(InjectorActionMode.Disabled)]
    [InlineData(InjectorActionMode.StickyTop)]
    [InlineData(InjectorActionMode.FloatingBottom)]
    [InlineData(InjectorActionMode.Draggable)]
    [InlineData(InjectorActionMode.SelectionSidebar)]
    public void JsonRoundTrip_PreservesModeAndColumns(InjectorActionMode mode) {
        var settings = new InjectorOverviewSettings { ActionMode = mode, ShowBrand = false, ShowSerialNumber = true, ShowCustomerName = true };
        var restored = InjectorOverviewSettings.FromJson(settings.ToJson());
        Assert.Equal(mode, restored.ActionMode);
        Assert.Equal(settings.GetVisibleColumns(), restored.GetVisibleColumns());
    }

    [Fact]
    public void NoColumns_IsInvalid() {
        var settings = new InjectorOverviewSettings { ShowPartNumber = false, ShowBrand = false, ShowType = false, ShowDateTime = false };
        Assert.False(settings.IsValid());
    }

    [Theory]
    [InlineData("invalid")]
    [InlineData("{\"ActionMode\":99}")]
    public void InvalidJson_ReturnsDefaults(string json) {
        Assert.Equal(InjectorActionMode.FloatingBottom, InjectorOverviewSettings.FromJson(json).ActionMode);
    }

    [Fact]
    public void Reset_RestoresDefaults() {
        var application = new ApplicationSettings { InjectorOverviewSettingsJson = new InjectorOverviewSettings { ActionMode = InjectorActionMode.Draggable }.ToJson() };
        application.ResetToDefaults();
        Assert.Equal(InjectorActionMode.FloatingBottom, InjectorOverviewSettings.FromJson(application.InjectorOverviewSettingsJson).ActionMode);
    }
}
