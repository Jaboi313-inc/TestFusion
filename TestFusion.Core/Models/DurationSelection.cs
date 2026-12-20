namespace TestFusion.Core.Models;

public enum DurationUnit {
    Milliseconds = 1,
    Seconds = 1000,
    Minutes = 60000,
    Hours = 3600000,
    Days = 86400000,
    Weeks = 604800000
}

public sealed record DurationUnitOption(DurationUnit Unit, int Factor);

public sealed record DurationSelection(int Value, DurationUnit Unit) {
    public static IReadOnlyList<DurationUnitOption> GetOptions(DurationUnit baseUnit, int maximumBaseValue) {
        if (!Enum.IsDefined(baseUnit)) { throw new ArgumentOutOfRangeException(nameof(baseUnit)); }
        if (maximumBaseValue < 1) { throw new ArgumentOutOfRangeException(nameof(maximumBaseValue)); }
        return Enum.GetValues<DurationUnit>()
            .Where(unit => (int)unit >= (int)baseUnit && (int)unit % (int)baseUnit == 0)
            .Select(unit => new DurationUnitOption(unit, (int)unit / (int)baseUnit))
            .Where(option => option.Factor <= maximumBaseValue)
            .ToArray();
    }

    public static DurationSelection ToDisplay(int baseValue, DurationUnit baseUnit, int maximumBaseValue) {
        var options = GetOptions(baseUnit, maximumBaseValue);
        if (baseValue < 1 || baseValue > maximumBaseValue) { return new DurationSelection(baseValue, baseUnit); }
        var option = options.Last(option => baseValue % option.Factor == 0);
        return new DurationSelection(baseValue / option.Factor, option.Unit);
    }

    public bool TryToBaseValue(DurationUnit baseUnit, int maximumBaseValue, out int baseValue) {
        var option = GetOptions(baseUnit, maximumBaseValue).FirstOrDefault(option => option.Unit == Unit);
        var converted = option == null ? 0L : (long)Value * option.Factor;
        baseValue = 0;
        if (converted < 1 || converted > maximumBaseValue) { return false; }
        baseValue = (int)converted;
        return true;
    }
}
