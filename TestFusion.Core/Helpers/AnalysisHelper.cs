using TestFusion.Core.Models;
using TestFusion.Core.Models.TestResult;

namespace TestFusion.Core.Helpers;

public static class AnalysisHelper {
    public static string NormalizeTestName(string name, bool groupTestsByBaseName) {
        var normalizedName = name.Replace(" : SKIPPED", "").Trim();

        if (!groupTestsByBaseName)
            return normalizedName;

        var separatorIndex = normalizedName.IndexOf(':');

        return separatorIndex >= 0
            ? normalizedName[..separatorIndex].Trim()
            : normalizedName;
    }

    public static string NormalizeTestName(string name) {
        return name.Split(" : ", 2, StringSplitOptions.None)[0].Trim();
    }

    public static string CreateCustomerKey(
        string? name,
        string? phone,
        string? mail,
        string? notes,
        bool matchName,
        bool matchPhone,
        bool matchMail,
        bool matchNotes) {
        var values = new List<string>();

        if (matchName)
            values.Add("NAME:" + NormalizeCustomerValue(name));

        if (matchPhone)
            values.Add("PHONE:" + NormalizeCustomerValue(phone));

        if (matchMail)
            values.Add("MAIL:" + NormalizeCustomerValue(mail));

        if (matchNotes)
            values.Add("NOTES:" + NormalizeCustomerValue(notes));

        return string.Join("\u001F", values);
    }

    public static string NormalizeCustomerValue(string? value) {
        if (value == null)
            return "<NULL>";

        var withoutHtml = System.Text.RegularExpressions.Regex.Replace(value, "<.*?>", " ");
        var decoded = System.Net.WebUtility.HtmlDecode(withoutHtml);

        var normalized = System.Text.RegularExpressions.Regex
            .Replace(decoded, @"\s+", " ")
            .Trim();

        if (normalized.Length == 0)
            return "<EMPTY>";

        return normalized.ToUpperInvariant();
    }

    public static string RemoveHtml(string? value) {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        return System.Net.WebUtility.HtmlDecode(
            System.Text.RegularExpressions.Regex.Replace(value, "<.*?>", ""));
    }

    public static string GetResultBackgroundColor(int resultColor) {
        return resultColor switch {
            1 => "#FF331C",
            2 => "#FF331C",
            3 => "#FF331C",
            4 => "#FF331C",
            5 => "#0000FF",
            6 => "#00AB4F",
            8 => "#FF331C",
            _ => "#FFFFFF"
        };
    }

    public static string GetResultTextColor(int resultColor) {
        return resultColor switch {
            1 => "#FFFFFF",
            2 => "#FFFFFF",
            3 => "#FFFFFF",
            4 => "#FFFFFF",
            5 => "#FFFFFF",
            6 => "#FFFFFF",
            8 => "#FFFFFF",
            _ => "#000000"
        };
    }

    public static bool IsFullySkippedTest(TestModel test, List<TestResultViewModel> injectors, bool groupTestsByBaseName) {
        var normalizedTestName = NormalizeTestName(test.TestName, groupTestsByBaseName);

        var injectorTests = injectors
            .Select(injector => FindNormalizedTest(injector, normalizedTestName, groupTestsByBaseName))
            .ToList();

        return injectorTests.Count > 0 && injectorTests.All(injectorTest => injectorTest != null && injectorTest.IsSkipped);
    }

    public static List<TestModel> GetDisplayTests(GeneratedModel model, IReadOnlyCollection<string>? selectedTests = null) {
        var groupTestsByBaseName = model.Settings.GroupTestsByBaseName;
        var selectedTestKeys = selectedTests?.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return model.AllTests
            .GroupBy(test => NormalizeTestName(test.TestName, groupTestsByBaseName), StringComparer.OrdinalIgnoreCase)
            .Select(group => group.First())
            .Where(test => model.Settings.ShowFullySkippedTests || !IsFullySkippedTest(test, model.Injectors, groupTestsByBaseName))
            .Where(test => selectedTestKeys == null || selectedTestKeys.Contains(NormalizeTestName(test.TestName, groupTestsByBaseName)))
            .ToList();
    }

    public static List<List<int>> GroupInjectorsByCustomer(GeneratedModel model) {
        return model.Injectors.Select((injector, index) => new { Injector = injector, Index = index })
            .GroupBy(item => CreateCustomerKey(item.Injector.Data.CustomerName, item.Injector.Data.CustomerPhone, item.Injector.Data.CustomerMail, item.Injector.Data.CustomerNotes, model.Settings.MatchCustomerName, model.Settings.MatchCustomerPhone, model.Settings.MatchCustomerMail, model.Settings.MatchCustomerNotes))
            .Select(group => group.Select(item => item.Index).ToList())
            .ToList();
    }

    public static IEnumerable<TestModel> GetMatchingTests(TestResultViewModel injector, string normalizedTestName, bool groupTestsByBaseName) {
        return injector.Data.Tests.Where(test => NormalizeTestName(test.TestName, groupTestsByBaseName) == normalizedTestName);
    }

    public static TestCellModel? FindNormalizedTest(TestResultViewModel injector, string normalizedTestName, bool groupTestsByBaseName) {
        return injector.NormalizedTests.FirstOrDefault(test => NormalizeTestName(test.TestName, groupTestsByBaseName) == normalizedTestName);
    }

    public static List<SubTestModel> GetTankDefinitions(IEnumerable<TestResultViewModel> injectors, string normalizedTestName, bool groupTestsByBaseName) {
        return injectors.SelectMany(injector => GetMatchingTests(injector, normalizedTestName, groupTestsByBaseName))
            .Where(test => test.TestStatus != 1)
            .SelectMany(test => test.SubTests ?? new())
            .GroupBy(tank => tank.TankName)
            .Select(group => group.First())
            .ToList();
    }

    public static SubTestModel? FindTankResult(TestResultViewModel injector, string normalizedTestName, string tankName, bool groupTestsByBaseName) {
        return GetMatchingTests(injector, normalizedTestName, groupTestsByBaseName)
            .SelectMany(test => test.SubTests ?? new())
            .FirstOrDefault(tank => tank.TankName == tankName);
    }
}
