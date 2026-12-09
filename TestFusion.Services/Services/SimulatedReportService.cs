using System.Globalization;
using System.Text.Json;
using TestFusion.Core.Models.TestResult;
using static TestFusion.Core.Helpers.AnalysisHelper;

namespace TestFusion.Services.Services;

public static class SimulatedReportService {
    public static TestResultModel CreateFakeTestReport(IEnumerable<string> reports) {
        var tests = GetAllUniqueTests(reports);
        var id = $"FAKE-{Guid.NewGuid():N}";

        for (var i = 0; i < tests.Count; i++) {
            var test = tests[i];

            test.TestId = i + 1;
            test.TestOrder = i + 1;

            GenerateFakeTestResults(test);
        }

        return new TestResultModel {
            Id = id,
            TimeOffTesting = DateTimeOffset.UtcNow,

            PartNumber = "FAKE-0001",
            PartBrand = "Test Brand",
            PartType = "Test Injector",

            CustomerName = "Test Customer",
            CustomerPhone = "0000000000",
            CustomerMail = "test@example.com",
            CustomerNotes = "Automatically generated test customer",

            TestNotes = "SIMULATED REPORT - Not actual measurements",
            InjectorSerialNumber = id,

            Tests = tests
        };
    }

    public static List<TestModel> GetAllUniqueTests(IEnumerable<string> reports) {
        var tests = reports
            .Select(x => JsonSerializer.Deserialize<TestResultModel>(x))
            .OfType<TestResultModel>()
            .SelectMany(x => x.Tests)
            .GroupBy(x => NormalizeTestName(x.TestName), StringComparer.OrdinalIgnoreCase)
            .Select(x => x
                .OrderBy(t => t.TestStatus == 1)
                .ThenByDescending(t => t.SubTests?.Count ?? 0)
                .First())
            .ToList();

        foreach (var test in tests) {
            test.TestName = NormalizeTestName(test.TestName);
        }

        return tests.OrderBy(x => x.TestName).ToList();
    }

    public static bool IsFakeReportId(string id) {
        return id.StartsWith("FAKE-", StringComparison.OrdinalIgnoreCase);
    }

    private static void GenerateFakeTestResults(TestModel test) {
        if (test.TestStatus == 1 || test.SubTests == null || test.SubTests.Count == 0 || test.SubTests.Any(x => x.Min > x.Max)) {
            test.TestStatus = 1;
            test.TestTime = 0;
            test.TestResponseTime = 0;
            test.TestType = string.Empty;
            test.SubTests = new List<SubTestModel>();
            return;
        }

        test.TestStatus = 4;
        test.TestTime = Random.Shared.Next(10, 61);
        test.TestResponseTime = test.TestResponseTime > 0 ? Random.Shared.Next(10, 101) : 0;

        foreach (var subTest in test.SubTests) {
            GenerateFakeSubTestResults(subTest);
        }
    }

    private static void GenerateFakeSubTestResults(SubTestModel subTest) {
        var resultCount = subTest.Results?.Count > 0 ? subTest.Results.Count : 4;
        var hasBlueRange = subTest.BlueMin >= subTest.Min && subTest.BlueMax <= subTest.Max && subTest.BlueMin <= subTest.BlueMax;

        var greenRanges = new List<(decimal Min, decimal Max)>();

        if (hasBlueRange) {
            if (subTest.Min < subTest.BlueMin) {
                greenRanges.Add((subTest.Min, (subTest.Min + subTest.BlueMin) / 2));
            }

            if (subTest.Max > subTest.BlueMax) {
                greenRanges.Add(((subTest.BlueMax + subTest.Max) / 2, subTest.Max));
            }
        }
        else {
            greenRanges.Add((subTest.Min, subTest.Max));
        }

        var chance = Random.Shared.Next(100);
        decimal min;
        decimal max;

        if (chance >= 80) {
            var deviation = Math.Max((subTest.Max - subTest.Min) * 0.1m, 0.000001m);

            if (subTest.Min >= deviation * 3 && Random.Shared.Next(2) == 0) {
                min = subTest.Min - deviation * 3;
                max = subTest.Min - deviation;
            }
            else {
                min = subTest.Max + deviation;
                max = subTest.Max + deviation * 3;
            }
        }
        else if (hasBlueRange && (chance < 40 || greenRanges.Count == 0)) {
            min = subTest.BlueMin;
            max = subTest.BlueMax;
        }
        else {
            var range = greenRanges[Random.Shared.Next(greenRanges.Count)];
            min = range.Min;
            max = range.Max;
        }

        subTest.Results = Enumerable.Range(0, resultCount)
            .Select(_ => GenerateRandomValue(min, max))
            .ToList();

        var resultMin = subTest.Results.Min();
        var resultAverage = subTest.Results.Average();
        var resultMax = subTest.Results.Max();

        subTest.ResultMin = CalculateDeviationPercentage(resultMin, subTest.Min, subTest.Max);
        subTest.ResultAverage = CalculateDeviationPercentage(resultAverage, subTest.Min, subTest.Max);
        subTest.ResultMax = CalculateDeviationPercentage(resultMax, subTest.Min, subTest.Max);

        if (resultMin < subTest.Min || resultMax > subTest.Max) {
            subTest.ResultColor = 1;
        }
        else if (hasBlueRange && resultMin >= subTest.BlueMin && resultMax <= subTest.BlueMax) {
            subTest.ResultColor = 5;
        }
        else {
            subTest.ResultColor = 6;
        }
    }

    private static decimal GenerateRandomValue(decimal min, decimal max) {
        var roundedMin = Math.Ceiling(min * 10) / 10;
        var roundedMax = Math.Floor(max * 10) / 10;

        var value = min + (decimal)Random.Shared.NextDouble() * (max - min);
        value = Math.Round(value, 1, MidpointRounding.AwayFromZero);

        if (roundedMin > roundedMax) {
            return value;
        }

        return Math.Clamp(value, roundedMin, roundedMax);
    }

    private static string CalculateDeviationPercentage(decimal value, decimal min, decimal max) {
        var target = (min + max) / 2;
        var tolerance = (max - min) / 2;

        if (tolerance == 0) {
            return value == target ? "0%" : string.Empty;
        }

        var percentage = Math.Round((value - target) / tolerance * 100, 0, MidpointRounding.AwayFromZero);
        return percentage.ToString("+0;-0;0", CultureInfo.InvariantCulture) + "%";
    }
}
