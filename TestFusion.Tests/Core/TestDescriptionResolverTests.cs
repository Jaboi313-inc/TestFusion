using TestFusion.Core.Helpers;

namespace TestFusion.Tests.Core;

public class TestDescriptionResolverTests {
    [Theory]
    [InlineData("LKT", "Bosch", "TestDescriptionLKT")]
    [InlineData("LKT.01", "Bosch", "TestDescriptionLKT")]
    [InlineData("RSP", "Delphi", "TestDescriptionRSP")]
    [InlineData("iVM.01", "Bosch", "TestDescriptionIVM")]
    [InlineData("iVM.04", "Denso", "TestDescriptionIVM")]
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
    public void GetDescriptionKey_UnknownTest_ReturnsNull(string testName) {
        Assert.Null(TestDescriptionResolver.GetDescriptionKey(testName, "Denso"));
    }
}