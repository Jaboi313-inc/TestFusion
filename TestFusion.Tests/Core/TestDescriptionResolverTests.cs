using TestFusion.Core.Helpers;

namespace TestFusion.Tests.Core;

public class TestDescriptionResolverTests {
    [Fact]
    public void GetKnownTests_ReturnsUniqueResolvableCodes() {
        var tests = TestDescriptionResolver.GetKnownTests().ToList();

        Assert.Equal(24, tests.Count);
        Assert.Equal(tests.Count, tests.Select(x => x.TestName).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(tests, test => Assert.NotNull(TestDescriptionResolver.GetDescriptionKey(test.TestName, test.PartBrand)));
        Assert.Contains(tests, test => test.TestName == "P10" && test.PartBrand == "Denso");
        Assert.Contains(tests, test => test.TestName == "CFL" && test.PartBrand == null);
        Assert.Contains(tests, test => test.TestName == "iVM-VL" && test.PartBrand == null);
        Assert.Contains(tests, test => test.TestName == "iVM-EM" && test.PartBrand == null);
        Assert.Contains(tests, test => test.TestName == "iVM-LL" && test.PartBrand == null);
        Assert.Contains(tests, test => test.TestName == "iVM-VE" && test.PartBrand == null);
        Assert.DoesNotContain(tests, test => test.TestName.StartsWith("iVM ", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void GetKnownDescriptionMappings_UsesActualResolverKeys() {
        var mappings = TestDescriptionResolver.GetKnownDescriptionMappings().ToList();

        Assert.NotEmpty(mappings);
        Assert.All(mappings, mapping => Assert.Equal(mapping.ResourceKey, TestDescriptionResolver.GetDescriptionKey(mapping.TestName, mapping.PartBrand)));
        Assert.Contains(mappings, x => x.TestName == "P01" && x.ResourceKey == "TestDescriptionDensoFullLoad");
        Assert.Contains(mappings, x => x.TestName == "P02" && x.ResourceKey == "TestDescriptionDensoFullLoad");
    }

    [Theory]
    [InlineData("LKT", "Bosch", "TestDescriptionLKT")]
    [InlineData("LKT.01", "Bosch", "TestDescriptionLKT")]
    [InlineData("RSP", "Delphi", "TestDescriptionRSP")]
    [InlineData("iVM.01", "Bosch", "TestDescriptionIVM")]
    [InlineData("iVM.04", "Denso", "TestDescriptionIVM")]
    [InlineData("iVM.ST", "Bosch", "TestDescriptionIVM")]
    [InlineData("iVM-ST", "Bosch", "TestDescriptionIVM")]
    [InlineData("ivm-st : SKIPPED", "Delphi", "TestDescriptionIVM")]
    [InlineData("iVM-ST : HP ERROR", "Denso", "TestDescriptionIVM")]
    [InlineData("iVM-VL", "Bosch", "TestDescriptionIVMVL")]
    [InlineData("iVM-EM", "Delphi", "TestDescriptionIVMEMTL")]
    [InlineData("iVM-EM/TL", "Bosch", "TestDescriptionIVMEMTL")]
    [InlineData("iVM-TL", "Bosch", "TestDescriptionIVMEMTL")]
    [InlineData("iVM-TL.01", "Bosch", "TestDescriptionIVMEMTL")]
    [InlineData("iVM-LL", "Bosch", "TestDescriptionIVMLL")]
    [InlineData("iVM-VE", "Bosch", "TestDescriptionIVMVE")]
    [InlineData("iVM-VE.01", "Bosch", "TestDescriptionIVMVE")]
    [InlineData("iVM-VE.02", "Bosch", "TestDescriptionIVMVE")]
    [InlineData("iVM-VE.02 : SKIPPED", "Delphi", "TestDescriptionIVMVE")]
    [InlineData("iVM-LL : HP ERROR", "Denso", "TestDescriptionIVMLL")]
    [InlineData("IVM VL", "Bosch", "TestDescriptionIVMVL")]
    [InlineData("IVM EM/TL", "Bosch", "TestDescriptionIVMEMTL")]
    [InlineData("IVM LL", "Bosch", "TestDescriptionIVMLL")]
    [InlineData("IVM VE", "Bosch", "TestDescriptionIVMVE")]
    [InlineData("ivm vl : SKIPPED", "Delphi", "TestDescriptionIVMVL")]
    [InlineData("iVM EM/TL : HP ERROR", "Denso", "TestDescriptionIVMEMTL")]
    [InlineData("IVM LL.01", "Bosch", "TestDescriptionIVMLL")]
    [InlineData("IVM VE / 01", "Delphi", "TestDescriptionIVMVE")]
    [InlineData("IVM VEX", "Bosch", "TestDescriptionIVM")]
    [InlineData("iVM-aDF", "Bosch", "TestDescriptionIVMADF")]
    [InlineData("NLT", "Denso", "TestDescriptionNLT")]
    public void GetDescriptionKey_GeneralTest_ReturnsExpectedKey(string testName, string partBrand, string expected) {
        Assert.Equal(expected, TestDescriptionResolver.GetDescriptionKey(testName, partBrand));
    }

    [Theory]
    [InlineData("P01", "TestDescriptionDensoFullLoad")]
    [InlineData("P02", "TestDescriptionDensoFullLoad")]
    [InlineData("P03", "TestDescriptionDensoFullLoad")]
    [InlineData("P04", "TestDescriptionDensoMediumLoad")]
    [InlineData("P05", "TestDescriptionDensoMediumLoad")]
    [InlineData("P06", "TestDescriptionDensoPilotPreInjection")]
    [InlineData("P07", "TestDescriptionDensoEmission")]
    [InlineData("P08", "TestDescriptionDensoEmission")]
    [InlineData("P09", "TestDescriptionDensoIdleLowLoad")]
    [InlineData("P10", "TestDescriptionDensoIdleLowLoad")]
    public void GetDescriptionKey_DensoTest_ReturnsExpectedKey(string testName, string expected) {
        Assert.Equal(expected, TestDescriptionResolver.GetDescriptionKey(testName, "Denso"));
    }

    [Theory]
    [InlineData("P01", "Bosch")]
    [InlineData("P06", "Delphi")]
    [InlineData("P10", "Continental")]
    public void GetDescriptionKey_DensoCodeForOtherBrand_ReturnsNull(string testName, string partBrand) {
        Assert.Null(TestDescriptionResolver.GetDescriptionKey(testName, partBrand));
    }

    [Theory]
    [InlineData("eRL")]
    [InlineData("FL(W)")]
    [InlineData("BFK")]
    [InlineData("USON.01")]
    [InlineData("P11")]
    [InlineData("P12")]
    [InlineData("iVM-STX")]
    [InlineData("iVM-VEX")]
    public void GetDescriptionKey_UnknownTest_ReturnsNull(string testName) {
        Assert.Null(TestDescriptionResolver.GetDescriptionKey(testName, "Denso"));
    }
}