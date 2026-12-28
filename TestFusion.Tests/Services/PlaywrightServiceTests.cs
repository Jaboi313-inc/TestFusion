using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Services;
using TestFusion.Services.Models;
using TestFusion.Services.Extensions;
using TestFusion.Tests.Helpers;

namespace TestFusion.Tests.Services;

public class PlaywrightServiceTests
{
    [Fact]
    public async Task DisposeAsync_WhenBrowserWasNeverStarted_DoesNotThrow()
    {
        var service = CreateEmptyService();

        var exception = await Record.ExceptionAsync(async () => await service.DisposeAsync());

        Assert.Null(exception);
    }

    [Theory]
    [InlineData("", "", false, "CarbonX e-mailadres is niet ingesteld.")]
    [InlineData("account@example.invalid", "", false, "CarbonX wachtwoord is niet ingesteld.")]
    [InlineData("", "example", true, "CarbonX e-mailadres is niet ingesteld.")]
    [InlineData("account@example.invalid", "", true, "CarbonX wachtwoord is niet ingesteld.")]
    public async Task Requests_WithoutCompleteCredentials_FailBeforeStartingBrowser(string email, string password, bool report, string message)
    {
        await using var service = new PlaywrightService(
            NullLogger<PlaywrightService>.Instance,
            Options.Create(new SiteSettings()),
            CreateScopeFactory(new TestSettingsService { Credentials = new CarbonXCredentials { Email = email, Password = password } }),
            new TestRuntimeSettingsReader());

        var exception = await Assert.ThrowsAsync<MissingCarbonXCredentialsException>(async () => {
            if (report) { await service.GetDataForId("test"); }
            else { await service.GetAllIDs(); }
        });

        Assert.Equal(message, exception.Message);
    }

    [Fact]
    public async Task Registration_ReusesBrowserOnlyWithinOneOperationScope()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IRuntimeSettingsReader>(new TestRuntimeSettingsReader());
        services.AddTestFusionSynchronization(new ConfigurationBuilder().Build());

        await using var provider = services.BuildServiceProvider();
        await using var first = provider.CreateAsyncScope();
        await using var second = provider.CreateAsyncScope();

        Assert.Same(first.ServiceProvider.GetRequiredService<IPlaywright>(), first.ServiceProvider.GetRequiredService<IPlaywright>());
        Assert.NotSame(first.ServiceProvider.GetRequiredService<IPlaywright>(), second.ServiceProvider.GetRequiredService<IPlaywright>());
    }

    [Trait("Category", "Integration")]
    [Fact(Skip = "Integration test: requires Microsoft Edge, network access and valid credentials.")]
    public async Task GetAllIDs_Live_ReturnsIds()
    {
        await using var service = CreateLiveService();

        var ids = await service.GetAllIDs();

        Assert.NotEmpty(ids);
        Assert.All(ids, id => Assert.False(string.IsNullOrWhiteSpace(id)));
    }

    [Trait("Category", "Integration")]
    [Fact(Skip = "Integration test: requires Microsoft Edge, network access and valid credentials.")]
    public async Task GetDataForId_Live_ReturnsJsonForRequestedReport()
    {
        await using var service = CreateLiveService();

        var ids = await service.GetAllIDs();
        Assert.NotEmpty(ids);

        var id = ids.First();
        var json = await service.GetDataForId(id);

        using var document = JsonDocument.Parse(json);

        Assert.Equal(id, document.RootElement.GetProperty("_id").GetString());
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task InitializeBrowser_ThenDisposeAsync_ClosesEdgeProcesses()
    {
        var processesBefore = GetEdgeProcessIds();

        var service = new PlaywrightService(
            NullLogger<PlaywrightService>.Instance,
            Options.Create(new SiteSettings()),
            CreateScopeFactory(new TestSettingsService {
                Credentials = new CarbonXCredentials { Email = "account@example.invalid", Password = "example" }
            }),
            new TestRuntimeSettingsReader());

        var initializeBrowser = typeof(PlaywrightService).GetMethod(
            "InitializeBrowser",
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.NotNull(initializeBrowser);

        var initializeTask = (Task)initializeBrowser.Invoke(service, null)!;
        await initializeTask;

        await Task.Delay(500);

        var startedProcesses = GetEdgeProcessIds()
            .Except(processesBefore)
            .ToList();

        Assert.NotEmpty(startedProcesses);

        await service.DisposeAsync();

        var timeout = DateTime.UtcNow.AddSeconds(10);

        while (DateTime.UtcNow < timeout && startedProcesses.Any(IsProcessRunning))
            await Task.Delay(250);

        Assert.All(startedProcesses, processId =>
            Assert.False(IsProcessRunning(processId), $"Edge process {processId} was not closed."));
    }

    [Trait("Category", "Integration")]
    [Fact]
    public async Task InitializeBrowser_NewOperation_DoesNotReusePreviousCookies()
    {
        var settings = new TestSettingsService {
            Credentials = new CarbonXCredentials { Email = "account@example.invalid", Password = "example" }
        };
        var options = Options.Create(new SiteSettings());
        var scopeFactory = CreateScopeFactory(settings);
        await using var first = new PlaywrightService(NullLogger<PlaywrightService>.Instance, options, scopeFactory, new TestRuntimeSettingsReader());
        await using var second = new PlaywrightService(NullLogger<PlaywrightService>.Instance, options, scopeFactory, new TestRuntimeSettingsReader());

        var initializeBrowser = typeof(PlaywrightService).GetMethod("InitializeBrowser", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var contextField = typeof(PlaywrightService).GetField("_context", BindingFlags.Instance | BindingFlags.NonPublic)!;
        await (Task)initializeBrowser.Invoke(first, null)!;
        var firstContext = (Microsoft.Playwright.IBrowserContext)contextField.GetValue(first)!;
        await firstContext.AddCookiesAsync([new Microsoft.Playwright.Cookie { Name = "session", Value = "example", Url = "https://example.invalid/" }]);
        Assert.Contains(await firstContext.CookiesAsync(), cookie => cookie.Name == "session");

        await (Task)initializeBrowser.Invoke(second, null)!;
        var secondContext = (Microsoft.Playwright.IBrowserContext)contextField.GetValue(second)!;
        Assert.Empty(await secondContext.CookiesAsync());
    }

    private static HashSet<int> GetEdgeProcessIds()
    {
        return Process.GetProcessesByName("msedge")
            .Select(process => process.Id)
            .ToHashSet();
    }

    private static bool IsProcessRunning(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static PlaywrightService CreateEmptyService()
    {
        return new PlaywrightService(
            NullLogger<PlaywrightService>.Instance,
            Options.Create(new SiteSettings()),
            CreateScopeFactory(new TestSettingsService()),
            new TestRuntimeSettingsReader());
    }

    private static PlaywrightService CreateLiveService()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables()
            .Build();

        var siteSettings = configuration.GetSection("SiteSettings").Get<SiteSettings>()
            ?? throw new InvalidOperationException("SiteSettings could not be loaded.");

        var email = configuration["AuthSettings:Email"];
        var password = configuration["AuthSettings:Password"];

        if (string.IsNullOrWhiteSpace(siteSettings.BaseUrl))
            throw new InvalidOperationException("SiteSettings:BaseUrl is empty.");

        if (string.IsNullOrWhiteSpace(siteSettings.ReportUrl))
            throw new InvalidOperationException("SiteSettings:ReportUrl is empty.");

        if (string.IsNullOrWhiteSpace(email))
            throw new InvalidOperationException("AuthSettings:Email environment variable is empty.");

        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("AuthSettings:Password environment variable is empty.");

        var settingsService = new TestSettingsService
        {
            Credentials = new CarbonXCredentials
            {
                Email = email,
                Password = password
            }
        };

        return new PlaywrightService(
            NullLogger<PlaywrightService>.Instance,
            Options.Create(siteSettings),
            CreateScopeFactory(settingsService),
            new TestRuntimeSettingsReader());
    }

    private static IServiceScopeFactory CreateScopeFactory(TestSettingsService settingsService)
    {
        var services = new ServiceCollection();

        services.AddScoped<ISettingsService>(_ => settingsService);

        var serviceProvider = services.BuildServiceProvider();

        return serviceProvider.GetRequiredService<IServiceScopeFactory>();
    }
}