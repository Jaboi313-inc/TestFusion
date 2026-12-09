using TestFusion.Core.Helpers;

namespace TestFusion.Tests.Core;

public class AnalysisHelperTests {
    [Theory]
    [InlineData("Leak test : skipped", true, "Leak test")]
    [InlineData("Leak test : Skipped", true, "Leak test")]
    [InlineData("iVM.04:HP ERROR", true, "iVM.04")]
    [InlineData("DFi [1400]", true, "DFi [1400]")]
    [InlineData("", true, "")]
    [InlineData("   ", true, "")]
    public void NormalizeTestName_WhenGroupingEnabled_ReturnsBaseTestName(
        string input,
        bool groupTestsByBaseName,
        string expected)
    {
        var result = AnalysisHelper.NormalizeTestName(input,
            groupTestsByBaseName);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("Leak test : skipped", false, "Leak test")]
    [InlineData("Leak test : Skipped", false, "Leak test")]
    [InlineData("iVM.04:HP ERROR", false, "iVM.04:HP ERROR")]
    [InlineData("DFi [1400]", false, "DFi [1400]")]
    [InlineData("", false, "")]
    [InlineData("   ", false, "")]
    public void NormalizeTestName_WhenGroupingDisabled_ReturnsCompleteTestName(
        string input,
        bool groupTestsByBaseName,
        string expected)
    {
        var result = AnalysisHelper.NormalizeTestName(input,
            groupTestsByBaseName);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData("<b>Hello</b>", "Hello")]
    [InlineData("Text<br>More", "TextMore")]
    [InlineData("", "")]
    public void RemoveHtml_ReturnsExpectedValue(string input, string expected)
    {
        Assert.Equal(
            expected,
            AnalysisHelper.RemoveHtml(input));
    }

    [Theory]
    [InlineData(null, "<NULL>")]
    [InlineData("", "<EMPTY>")]
    [InlineData("   ", "<EMPTY>")]
    [InlineData("EGA", "EGA")]
    [InlineData("ega", "EGA")]
    [InlineData("  EGA  ", "EGA")]
    [InlineData("<b>EGA</b>", "EGA")]
    [InlineData("EGA   Test", "EGA TEST")]
    public void NormalizeCustomerValue_ReturnsExpectedValue(
        string? input,
        string expected)
    {
        Assert.Equal(
            expected,
            AnalysisHelper.NormalizeCustomerValue(input));
    }

    [Fact]
    public void CreateCustomerKey_AllMatchesEnabled_UsesAllCustomerValues()
    {
        var result = AnalysisHelper.CreateCustomerKey("EGA",
            "0123456789",
            "test@example.com",
            "Note",
            true,
            true,
            true,
            true);

        Assert.Equal(
            "NAME:EGA\u001FPHONE:0123456789\u001FMAIL:TEST@EXAMPLE.COM\u001FNOTES:NOTE",
            result);
    }

    [Fact]
    public void CreateCustomerKey_OnlyNameEnabled_UsesOnlyCustomerName()
    {
        var result = AnalysisHelper.CreateCustomerKey("EGA",
            "0123456789",
            "test@example.com",
            "Note",
            true,
            false,
            false,
            false);

        Assert.Equal(
            "NAME:EGA",
            result);
    }

    [Fact]
    public void CreateCustomerKey_NameAndMailEnabled_UsesOnlySelectedValues()
    {
        var result = AnalysisHelper.CreateCustomerKey("EGA",
            "0123456789",
            "test@example.com",
            "Note",
            true,
            false,
            true,
            false);

        Assert.Equal(
            "NAME:EGA\u001FMAIL:TEST@EXAMPLE.COM",
            result);
    }

    [Theory]
    [InlineData(1, "#FF331C")]
    [InlineData(2, "#FF331C")]
    [InlineData(3, "#FF331C")]
    [InlineData(4, "#FF331C")]
    [InlineData(5, "#0000FF")]
    [InlineData(6, "#00AB4F")]
    [InlineData(8, "#FF331C")]
    [InlineData(0, "#FFFFFF")]
    [InlineData(99, "#FFFFFF")]
    public void GetResultBackgroundColor_ReturnsExpectedValue(
        int input,
        string expected)
    {
        Assert.Equal(
            expected,
            AnalysisHelper.GetResultBackgroundColor(input));
    }

    [Theory]
    [InlineData(1, "#FFFFFF")]
    [InlineData(2, "#FFFFFF")]
    [InlineData(3, "#FFFFFF")]
    [InlineData(4, "#FFFFFF")]
    [InlineData(5, "#FFFFFF")]
    [InlineData(6, "#FFFFFF")]
    [InlineData(8, "#FFFFFF")]
    [InlineData(0, "#000000")]
    [InlineData(99, "#000000")]
    public void GetResultTextColor_ReturnsExpectedValue(
        int input,
        string expected)
    {
        Assert.Equal(
            expected,
            AnalysisHelper.GetResultTextColor(input));
    }
}
