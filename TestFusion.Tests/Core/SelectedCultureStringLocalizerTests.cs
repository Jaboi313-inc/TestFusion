using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Helpers;
using TestFusion.Services.Services;

namespace TestFusion.Tests.Core;

public class SelectedCultureStringLocalizerTests {
    [Fact]
    public async Task Indexers_UseSelectedCultureEvenWhenAsyncContextUsesAnotherCulture() {
        using var services = CreateServices();
        var culture = CultureInfo.GetCultureInfo("nl-NL");
        var localizer = CreateLocalizer(services, () => culture);
        var previousCulture = CultureInfo.CurrentCulture;
        var previousUICulture = CultureInfo.CurrentUICulture;

        try {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");

            Assert.Equal("Instellingen", localizer["PageTitleSettings"].Value);
            Assert.Equal("1,5 geselecteerde testresultaten verwijderd", localizer["DebugSelectedRowsDeleted", 1.5].Value);
            Assert.Equal("Instellingen", await Task.Run(() => localizer["PageTitleSettings"].Value));
            Assert.Equal("en-US", CultureInfo.CurrentCulture.Name);
            Assert.Equal("en-US", CultureInfo.CurrentUICulture.Name);

            culture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nl-NL");
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("nl-NL");

            Assert.Equal("Settings", localizer["PageTitleSettings"].Value);
            Assert.Equal("1.5 selected TestReports deleted", localizer["DebugSelectedRowsDeleted", 1.5].Value);
            Assert.Equal("nl-NL", CultureInfo.CurrentCulture.Name);
            Assert.Equal("nl-NL", CultureInfo.CurrentUICulture.Name);
        } finally {
            CultureInfo.CurrentCulture = previousCulture;
            CultureInfo.CurrentUICulture = previousUICulture;
        }
    }

    [Fact]
    public void GetAllStrings_UsesSelectedCultureAndSupportsExplicitLanguage() {
        using var services = CreateServices();
        var localizer = CreateLocalizer(services, () => CultureInfo.GetCultureInfo("nl-NL"));

        Assert.Equal("Instellingen", localizer.GetAllStrings(false).Single(value => value.Name == "PageTitleSettings").Value);
        Assert.Equal("Settings", localizer.GetAllStrings(CultureInfo.GetCultureInfo("en-US"), false).Single(value => value.Name == "PageTitleSettings").Value);
        Assert.Equal("Instellingen", localizer["PageTitleSettings"].Value);
    }

    [Theory]
    [InlineData("nl-NL")]
    [InlineData("en-US")]
    public void DescriptionOverview_KeepsBothTranslations(string selectedCulture) {
        using var services = CreateServices();
        var localizer = CreateLocalizer(services, () => CultureInfo.GetCultureInfo(selectedCulture));

        var row = TestOverviewService.BuildDescriptionResourceOverview([], localizer).Single(item => item.ResourceKey == "TestDescriptionIVM");

        Assert.StartsWith("Meting van de inspuithoeveelheid", row.DutchDescription);
        Assert.StartsWith("Injector volume measurement test", row.EnglishDescription);
        Assert.True(row.HasDutchDescription);
        Assert.True(row.HasEnglishDescription);
    }

    private static ServiceProvider CreateServices() {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddLocalization(options => options.ResourcesPath = "Resources");
        return services.BuildServiceProvider();
    }

    private static SelectedCultureStringLocalizer<SharedResource> CreateLocalizer(IServiceProvider services, Func<CultureInfo> getCulture) =>
        new(services.GetRequiredService<IStringLocalizerFactory>().Create(typeof(SharedResource)), getCulture);
}
