using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public static class ResultLimitRuleEditor {
    public static bool Insert(ResultLimitSettings settings, int index) {
        var rules = settings.Rules;
        if (rules.Count >= 20 || index < 0 || index > rules.Count) { return false; }
        if (rules.Count == 0) {
            rules.Add(new ResultLimitRule { FromTotal = 0, Step = 250 });
            return true;
        }

        if (index == 0) { return false; }
        var previous = rules[index - 1];
        var next = index < rules.Count ? rules[index] : null;
        long from = next == null
            ? (long)previous.FromTotal + Math.Max(1, previous.Step)
            : ThresholdBetween(previous.FromTotal, next.FromTotal);
        rules.Insert(index, new ResultLimitRule { FromTotal = ClampThreshold(from), Step = previous.Step });
        NormalizeThresholds(rules);
        return true;
    }

    public static bool Remove(ResultLimitSettings settings, int index) {
        var rules = settings.Rules;
        if (rules.Count <= 1 || index < 0 || index >= rules.Count) { return false; }
        rules.RemoveAt(index);
        NormalizeThresholds(rules);
        return true;
    }

    public static bool Move(ResultLimitSettings settings, int index, int direction) {
        var rules = settings.Rules;
        if (direction is not (-1 or 1) || index < 0 || index >= rules.Count) { return false; }
        var target = index + direction;
        if (target < 0 || target >= rules.Count) { return false; }
        var rule = rules[index];
        rules.RemoveAt(index);
        rules.Insert(target, rule);
        rules[0].FromTotal = 0;

        if (target > 0) {
            var previous = rules[target - 1];
            var next = target + 1 < rules.Count ? rules[target + 1] : null;
            var from = next == null
                ? Math.Max(rule.FromTotal, (long)previous.FromTotal + 1)
                : ThresholdBetween(previous.FromTotal, next.FromTotal);
            rule.FromTotal = ClampThreshold(from);
        }
        NormalizeThresholds(rules);
        return true;
    }

    private static long ThresholdBetween(int previous, int next) =>
        (long)next > (long)previous + 1 ? ((long)previous + next) / 2 : (long)previous + 1;

    private static int ClampThreshold(long value) => (int)Math.Clamp(value, 0L, int.MaxValue);

    private static void NormalizeThresholds(List<ResultLimitRule> rules) {
        rules[0].FromTotal = 0;
        for (var index = 1; index < rules.Count; index++) {
            var minimum = (long)rules[index - 1].FromTotal + 1;
            var maximum = int.MaxValue - (rules.Count - 1 - index);
            rules[index].FromTotal = (int)Math.Clamp((long)rules[index].FromTotal, minimum, maximum);
        }
    }
}
