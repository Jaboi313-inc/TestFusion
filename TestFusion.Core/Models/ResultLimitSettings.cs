using System.Text.Json;

namespace TestFusion.Core.Models;

public class ResultLimitSettings {
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public int MaxOptions { get; set; } = 5;

    public List<ResultLimitRule> Rules { get; set; } = [
        new() { FromTotal = 0, Step = 25 },
        new() { FromTotal = 101, Step = 50 },
        new() { FromTotal = 251, Step = 250 },
        new() { FromTotal = 501, Step = 500 },
        new() { FromTotal = 2001, Step = 1000 },
        new() { FromTotal = 5001, Step = 5000 }
    ];

    public static ResultLimitSettings CreateDefault() { return new ResultLimitSettings(); }

    public static ResultLimitSettings FromJson(string? json) {
        if (string.IsNullOrWhiteSpace(json)) { return CreateDefault(); }
        try {
            var settings = JsonSerializer.Deserialize<ResultLimitSettings>(json, JsonOptions);
            return GetValidationErrorKey(settings) == null ? settings! : CreateDefault();
        }
        catch (JsonException) { return CreateDefault(); }
    }

    public static string ToJson(ResultLimitSettings settings) {
        return JsonSerializer.Serialize(settings, JsonOptions);
    }

    public static string? GetValidationErrorKey(ResultLimitSettings? settings) {
        if (settings == null) { return "SettingsResultLimitsErrorRules"; }
        if (settings.MaxOptions is < 2 or > 10) { return "SettingsResultLimitsErrorMaximum"; }
        if (settings.Rules == null || settings.Rules.Count is < 1 or > 20) { return "SettingsResultLimitsErrorRules"; }
        if (settings.Rules.Any(rule => rule is null || rule.FromTotal < 0 || rule.Step < 1)) { return "SettingsResultLimitsErrorRuleValues"; }
        if (!settings.Rules.Any(rule => rule.FromTotal == 0)) { return "SettingsResultLimitsErrorInitialRule"; }
        if (settings.Rules.Select(rule => rule.FromTotal).Distinct().Count() != settings.Rules.Count) { return "SettingsResultLimitsErrorDuplicateRules"; }
        return null;
    }
}

public class ResultLimitRule {
    public int FromTotal { get; set; }
    public int Step { get; set; }
}

public static class ResultLimitOptionBuilder {
    private static readonly int[] BaseLimits = [25, 50, 100];

    public static List<int> Create(int totalCount, ResultLimitSettings settings) {
        if (totalCount <= 0) { return []; }
        if (ResultLimitSettings.GetValidationErrorKey(settings) != null) { settings = ResultLimitSettings.CreateDefault(); }

        var rule = settings.Rules.Where(x => x.FromTotal <= totalCount).MaxBy(x => x.FromTotal)!;
        var maximum = Math.Max(1, settings.MaxOptions - 1);
        var fixedCandidates = BaseLimits.Where(x => x < totalCount).ToList();

        var progressionStart = (long)rule.Step;
        var progressionEnd = progressionStart < totalCount
            ? progressionStart + ((totalCount - 1L - progressionStart) / rule.Step) * rule.Step
            : -1;

        var firstCandidate = fixedCandidates.Count > 0 ? fixedCandidates.Min() : int.MaxValue;
        var lastCandidate = fixedCandidates.Count > 0 ? fixedCandidates.Max() : 0;
        if (progressionEnd >= 0) {
            firstCandidate = Math.Min(firstCandidate, rule.Step);
            lastCandidate = Math.Max(lastCandidate, (int)progressionEnd);
        }
        if (firstCandidate == int.MaxValue) { return []; }

        var selected = new SortedSet<int>();
        if (selected.Count < maximum) { selected.Add(firstCandidate); }
        if (selected.Count < maximum) { selected.Add(lastCandidate); }

        while (selected.Count < maximum) {
            var values = selected.ToArray();
            var bestCandidate = 0;
            var bestGap = -1.0;

            for (var i = 0; i < values.Length - 1; i++) {
                var lower = values[i];
                var upper = values[i + 1];
                var target = Math.Sqrt((double)lower * upper);
                var candidate = FindNearest(target, lower, upper, fixedCandidates, rule, progressionEnd);
                if (candidate == 0) { continue; }
                var gap = Math.Log((double)upper / lower);
                if (gap <= bestGap) { continue; }
                bestGap = gap;
                bestCandidate = candidate;
            }

            if (bestCandidate == 0) { break; }
            selected.Add(bestCandidate);
        }

        return selected.ToList();
    }

    private static int FindNearest(double target, int lower, int upper, List<int> fixedCandidates, ResultLimitRule rule, long progressionEnd) {
        var candidates = new List<int>(fixedCandidates.Where(x => x > lower && x < upper));
        if (progressionEnd >= rule.Step) {
            var approximateIndex = (long)Math.Floor((target - rule.Step) / rule.Step);
            var lastIndex = (progressionEnd - rule.Step) / rule.Step;
            for (var offset = -1; offset <= 2; offset++) {
                var index = approximateIndex + offset;
                if (index < 0 || index > lastIndex) { continue; }
                var value = (int)(rule.Step + index * rule.Step);
                if (value > lower && value < upper) { candidates.Add(value); }
            }
        }
        return candidates.Count == 0 ? 0 : candidates.MinBy(x => Math.Abs(Math.Log(x / target)));
    }
}