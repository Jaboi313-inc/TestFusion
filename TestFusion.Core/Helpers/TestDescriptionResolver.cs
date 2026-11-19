namespace TestFusion.Core.Helpers;

public static class TestDescriptionResolver {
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

        return code switch {
            "P01" or "P02" or "P03" => "TestDescriptionDensoFullLoad",
            "P04" or "P05" => "TestDescriptionDensoMediumLoad",
            "P06" => "TestDescriptionDensoPilotPreInjection",
            "P07" or "P08" => "TestDescriptionDensoEmission",
            "P09" or "P10" => "TestDescriptionDensoIdleLowLoad",
            _ => null
        };
    }

    private static string? GetGeneralDescriptionKey(string testName) {
        if (IsCode(testName, "iVM-aDF")) return "TestDescriptionIVMADF";
        if (IsCode(testName, "R2LC")) return "TestDescriptionR2LC";
        if (IsCode(testName, "CFL")) return "TestDescriptionCFL";
        if (IsCode(testName, "NLT")) return "TestDescriptionNLT";
        if (IsCode(testName, "RSP")) return "TestDescriptionRSP";
        if (IsCode(testName, "SPR")) return "TestDescriptionSPR";
        if (IsCode(testName, "MIM")) return "TestDescriptionMIM";
        if (IsCode(testName, "ANOP")) return "TestDescriptionANOP";
        if (IsCode(testName, "LKT")) return "TestDescriptionLKT";
        if (IsCode(testName, "iVM")) return "TestDescriptionIVM";

        return null;
    }

    private static bool IsCode(string testName, string code) {
        if (string.Equals(testName, code, StringComparison.OrdinalIgnoreCase)) return true;
        if (!testName.StartsWith(code, StringComparison.OrdinalIgnoreCase) || testName.Length == code.Length) return false;

        var separator = testName[code.Length];

        return separator == '.' || separator == ':' || separator == '/' || char.IsWhiteSpace(separator);
    }
}