using TestFusion.Services.Services;
using System.Text;
using TestFusion.Core.Enums;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class PDFServiceTests
{
    private readonly TestStringLocalizer _localizer = new();
    private readonly TimeZoneService _timeZoneService = new();

    [Theory]
    [InlineData(PdfLayoutModeEnum.Compact)]
    [InlineData(PdfLayoutModeEnum.KeepTestTogether)]
    [InlineData(PdfLayoutModeEnum.OneTestPerPage)]
    public void Generate_ForEachLayout_ReturnsPdf(PdfLayoutModeEnum mode)
    {
        var model = TestData.CreateGeneratedModel();

        var bytes = PDFService.Generate(model, mode, _localizer, _timeZoneService);

        Assert.NotEmpty(bytes);
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Generate_UnknownLayout_FallsBackToDefaultAndReturnsPdf()
    {
        var bytes = PDFService.Generate(
            TestData.CreateGeneratedModel(),
            (PdfLayoutModeEnum)999,
            _localizer,
            _timeZoneService);

        Assert.NotEmpty(bytes);
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

    [Fact]
    public void Generate_EmptyModel_ReturnsPdf()
    {
        var bytes = PDFService.Generate(
            new TestFusion.Core.Models.GeneratedModel(),
            PdfLayoutModeEnum.Compact,
            _localizer,
            _timeZoneService);

        Assert.NotEmpty(bytes);
        Assert.True(bytes.Length > 4);
        Assert.Equal("%PDF", Encoding.ASCII.GetString(bytes, 0, 4));
    }

}
