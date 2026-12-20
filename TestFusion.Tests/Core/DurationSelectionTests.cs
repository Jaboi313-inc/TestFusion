using TestFusion.Core.Models;

namespace TestFusion.Tests.Core;

public class DurationSelectionTests {
    [Theory]
    [InlineData(720, DurationUnit.Minutes, 10080, 12, DurationUnit.Hours)]
    [InlineData(10080, DurationUnit.Minutes, 10080, 1, DurationUnit.Weeks)]
    [InlineData(75, DurationUnit.Minutes, 10080, 75, DurationUnit.Minutes)]
    [InlineData(60, DurationUnit.Seconds, 3600, 1, DurationUnit.Minutes)]
    [InlineData(30, DurationUnit.Days, 3650, 30, DurationUnit.Days)]
    [InlineData(28, DurationUnit.Days, 3650, 4, DurationUnit.Weeks)]
    [InlineData(2000, DurationUnit.Milliseconds, 3600000, 2, DurationUnit.Seconds)]
    [InlineData(1500, DurationUnit.Milliseconds, 3600000, 1500, DurationUnit.Milliseconds)]
    public void ToDisplay_UsesLargestExactUnitWithoutChangingValue(int stored, DurationUnit baseUnit, int maximum, int value, DurationUnit unit) {
        var selection = DurationSelection.ToDisplay(stored, baseUnit, maximum);

        Assert.Equal(value, selection.Value);
        Assert.Equal(unit, selection.Unit);
        Assert.True(selection.TryToBaseValue(baseUnit, maximum, out var converted));
        Assert.Equal(stored, converted);
    }

    [Theory]
    [InlineData(8, DurationUnit.Days, DurationUnit.Minutes, 10080)]
    [InlineData(1, DurationUnit.Seconds, DurationUnit.Minutes, 10080)]
    [InlineData(0, DurationUnit.Minutes, DurationUnit.Minutes, 10080)]
    [InlineData(int.MaxValue, DurationUnit.Hours, DurationUnit.Milliseconds, 3600000)]
    public void TryToBaseValue_InvalidDuration_ReturnsFalse(int value, DurationUnit unit, DurationUnit baseUnit, int maximum) {
        Assert.False(new DurationSelection(value, unit).TryToBaseValue(baseUnit, maximum, out _));
    }

    [Fact]
    public void GetOptions_DoesNotAllowUnitsBelowStoragePrecisionOrAboveLimit() {
        var units = DurationSelection.GetOptions(DurationUnit.Seconds, 3600).Select(option => option.Unit);

        Assert.Equal(new[] { DurationUnit.Seconds, DurationUnit.Minutes, DurationUnit.Hours }, units);
    }
}
