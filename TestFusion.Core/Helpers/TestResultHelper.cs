using System.Globalization;
using TestFusion.Core.Models.TestResult;

namespace TestFusion.Core.Helpers;

public static class TestResultHelper {
    public static (decimal Min, decimal Average, decimal Max) GetStatistics(IReadOnlyCollection<decimal> values) => (values.Min(), values.Average(), values.Max());

    public static (decimal Target, decimal Tolerance) GetLimit(decimal min, decimal max) {
        var target = (min + max) / 2;
        return (target, target - min);
    }

    public static int ClassifySimulatedResult(SubTestModel tank, decimal min, decimal max, bool hasBlueRange) {
        if (min < tank.Min || max > tank.Max) { return 1; }
        return hasBlueRange && min >= tank.BlueMin && max <= tank.BlueMax ? 5 : 6;
    }

    public static string CalculateDeviationPercentage(decimal value, decimal min, decimal max) {
        var target = (min + max) / 2;
        var tolerance = (max - min) / 2;

        if (tolerance == 0) {
            return value == target ? "0%" : string.Empty;
        }

        var percentage = Math.Round((value - target) / tolerance * 100, 0, MidpointRounding.AwayFromZero);
        return percentage.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%";
    }
}
