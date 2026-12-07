using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class TestSelectionWindowTests {
    [Theory]
    [InlineData(30, TestSelectionTimeUnit.Minutes, 30)]
    [InlineData(12, TestSelectionTimeUnit.Hours, 720)]
    [InlineData(7, TestSelectionTimeUnit.Days, 10080)]
    [InlineData(2, TestSelectionTimeUnit.Weeks, 20160)]
    public void ToMinutes_ConvertsCorrectly(int value, TestSelectionTimeUnit unit, long expected) {
        Assert.True(TestSelectionWindow.IsValid(value, unit));
        Assert.Equal(expected, TestSelectionWindow.ToMinutes(value, unit));
    }

    [Theory]
    [InlineData(0, TestSelectionTimeUnit.Days)]
    [InlineData(53, TestSelectionTimeUnit.Weeks)]
    [InlineData(1, (TestSelectionTimeUnit)99)]
    public void IsValid_RejectsInvalidPeriod(int value, TestSelectionTimeUnit unit) {
        Assert.False(TestSelectionWindow.IsValid(value, unit));
    }

    [Fact]
    public void ToDisplay_DefaultIsSevenDays() {
        var display = TestSelectionWindow.ToDisplay(TestSelectionWindow.DefaultMinutes);
        Assert.Equal(7, display.Value);
        Assert.Equal(TestSelectionTimeUnit.Days, display.Unit);
    }

    [Fact]
    public void ToDisplay_PreservesDurationInMinutes() {
        const int minutes = 2 * 7 * 24 * 60;
        var display = TestSelectionWindow.ToDisplay(minutes);
        Assert.Equal(minutes, TestSelectionWindow.ToMinutes(display.Value, display.Unit));
    }
}