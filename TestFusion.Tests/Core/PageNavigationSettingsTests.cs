using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class PageNavigationSettingsTests {
    [Theory]
    [InlineData(0, 0, false, false, false)]
    [InlineData(150, 0, true, false, false)]
    [InlineData(0, 300, false, true, false)]
    [InlineData(150, 300, true, true, true)]
    [InlineData(100, 250, false, false, false)]
    public void GetVisibleButtons_RequiresBothAxesForTopLeft(double x, double y, bool left, bool top, bool start) {
        var settings = new PageNavigationSettings { ShowBackToLeft = true, ShowBackToTop = true, ShowBackToStart = true };
        Assert.Equal((left, top, start), settings.GetVisibleButtons(x, y));
    }

    [Fact]
    public void GetVisibleButtons_DisabledSettingsHideAllButtons() {
        Assert.Equal((false, false, false), new PageNavigationSettings().GetVisibleButtons(150, 300));
    }
}
