namespace TestFusion.Core.Helpers;

public static class TestDescriptionResolver {
    private static readonly (string Code, string Key)[] GeneralDescriptions = [
        ("iVM-aDF", "TestDescriptionIVMADF"),
        ("R2LC", "TestDescriptionR2LC"),
        ("CFL", "TestDescriptionCFL"),
        ("NLT", "TestDescriptionNLT"),
        ("RSP", "TestDescriptionRSP"),
        ("SPR", "TestDescriptionSPR"),
        ("MIM", "TestDescriptionMIM"),
        ("aNOP", "TestDescriptionANOP"),
        ("LKT", "TestDescriptionLKT"),
        ("iVM-VL", "TestDescriptionIVMVL"),
        ("iVM-EM", "TestDescriptionIVMEMTL"),
        ("iVM-LL", "TestDescriptionIVMLL"),
        ("iVM-VE", "TestDescriptionIVMVE"),
        ("iVM", "TestDescriptionIVM")
    ];

    private static readonly (string Code, string Key)[] DescriptionAliases = [
        ("iVM VL", "TestDescriptionIVMVL"),
        ("iVM EM", "TestDescriptionIVMEMTL"),
        ("iVM TL", "TestDescriptionIVMEMTL"),
        ("iVM-TL", "TestDescriptionIVMEMTL"),
        ("iVM LL", "TestDescriptionIVMLL"),
        ("iVM VE", "TestDescriptionIVMVE"),
        ("iVM-ST", "TestDescriptionIVM")
    ];

    private static readonly Dictionary<string, string> DensoDescriptions = new(StringComparer.OrdinalIgnoreCase) {
        ["P01"] = "TestDescriptionDensoFullLoad",
        ["P02"] = "TestDescriptionDensoFullLoad",
        ["P03"] = "TestDescriptionDensoFullLoad",
        ["P04"] = "TestDescriptionDensoMediumLoad",
        ["P05"] = "TestDescriptionDensoMediumLoad",
        ["P06"] = "TestDescriptionDensoPilotPreInjection",
        ["P07"] = "TestDescriptionDensoEmission",
        ["P08"] = "TestDescriptionDensoEmission",
        ["P09"] = "TestDescriptionDensoIdleLowLoad",
        ["P10"] = "TestDescriptionDensoIdleLowLoad"
    };

    public static IEnumerable<(string TestName, string? PartBrand, string ResourceKey)> GetKnownDescriptionMappings() {
        foreach (var description in GeneralDescriptions) {
            yield return (description.Code, null, description.Key);
        }

        foreach (var description in DensoDescriptions) {
            yield return (description.Key, "Denso", description.Value);
        }
    }

    public static IEnumerable<(string TestName, string? PartBrand)> GetKnownTests() {
        return GetKnownDescriptionMappings().Select(x => (x.TestName, x.PartBrand));
    }

    public static string? GetDescriptionKey(string testName, string? partBrand) {
        if (string.IsNullOrWhiteSpace(testName)) return null;

        var normalizedTestName = NormalizeTestName(testName);

        if (string.Equals(partBrand?.Trim(), "Denso", StringComparison.OrdinalIgnoreCase)) {
            var densoDescriptionKey = GetDensoDescriptionKey(normalizedTestName);
            if (densoDescriptionKey != null) return densoDescriptionKey;
        }

        return GetGeneralDescriptionKey(normalizedTestName);
    }

    private static string NormalizeTestName(string testName) {
        return testName.Replace(" : SKIPPED", "", StringComparison.OrdinalIgnoreCase).Trim();
    }

    private static string? GetDensoDescriptionKey(string testName) {
        if (testName.Length < 3 || char.ToUpperInvariant(testName[0]) != 'P' || !char.IsDigit(testName[1]) || !char.IsDigit(testName[2])) return null;
        if (testName.Length > 3 && char.IsLetterOrDigit(testName[3])) return null;

        var code = testName[..3].ToUpperInvariant();

        return DensoDescriptions.TryGetValue(code, out var key) ? key : null;
    }

    private static string? GetGeneralDescriptionKey(string testName) {
        foreach (var alias in DescriptionAliases) {
            if (IsCode(testName, alias.Code)) return alias.Key;
        }

        foreach (var description in GeneralDescriptions) {
            if (IsCode(testName, description.Code)) return description.Key;
        }

        return null;
    }

    private static bool IsCode(string testName, string code) {
        if (string.Equals(testName, code, StringComparison.OrdinalIgnoreCase)) return true;
        if (!testName.StartsWith(code, StringComparison.OrdinalIgnoreCase) || testName.Length == code.Length) return false;

        var separator = testName[code.Length];

        return separator == '.' || separator == ':' || separator == '/' || char.IsWhiteSpace(separator);
    }
}
