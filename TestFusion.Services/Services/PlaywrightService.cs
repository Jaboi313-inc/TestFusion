using System.Diagnostics;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Playwright;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;
using TestFusion.Services.Models;

public class PlaywrightService : TestFusion.Core.Interfaces.IPlaywright, IAsyncDisposable
{
    private readonly ILogger<PlaywrightService> _logger;
    private readonly SiteSettings _siteSettings;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IRuntimeSettingsReader _runtimeSettings;

    private Microsoft.Playwright.IPlaywright? _playwright;
    private IBrowser? _browser;
    private IBrowserContext? _context;
    private CarbonXCredentials? _credentials;
    private bool _disposed;

    private readonly SemaphoreSlim _browserLock = new(1, 1);
    private readonly SemaphoreSlim _loginLock = new(1, 1);

    public PlaywrightService(
        ILogger<PlaywrightService> logger,
        IOptions<SiteSettings> siteSettings,
        IServiceScopeFactory scopeFactory,
        IRuntimeSettingsReader runtimeSettings)
    {
        _logger = logger;
        _siteSettings = siteSettings.Value;
        _scopeFactory = scopeFactory;
        _runtimeSettings = runtimeSettings;
    }

    public async Task<List<string>> GetAllIDs()
    {
        var stopwatch = Stopwatch.StartNew();

        _logger.LogDebug("Retrieving report IDs");

        var page = await CreatePage();

        try
        {
            await GoToSite(page);
            await EnsureLoggedIn(page);

            var lengthSelect = page.Locator(
                "select[name='client_machine_report_length']");

            await lengthSelect.WaitForAsync(new()
            {
                State = WaitForSelectorState.Visible
            });

            var responseTask = page.WaitForResponseAsync(r =>
                r.Url.Contains("get-machines-report-list") &&
                r.Url.Contains("length=-1") &&
                r.Request.Method == "GET" &&
                r.Status == 200);

            await lengthSelect.SelectOptionAsync("-1");

            var selectedValue = await lengthSelect.InputValueAsync();

            if (selectedValue != "-1")
            {
                _logger.LogWarning(
                    "Report list length could not be set to All. Actual value: {Value}",
                    selectedValue);
            }
            else
            {
                _logger.LogDebug("Report list length set to All");
            }

            var response = await responseTask;

            _logger.LogDebug(
                "Report list request completed: {Url}",
                response.Request.Url);

            var json = await response.TextAsync();

            using var doc = JsonDocument.Parse(json);

            var root = doc.RootElement;

            var recordsTotal =
                root.TryGetProperty("recordsTotal", out var recordsTotalElement)
                    ? recordsTotalElement.GetInt32()
                    : 0;

            var recordsFiltered =
                root.TryGetProperty("recordsFiltered", out var recordsFilteredElement)
                    ? recordsFilteredElement.GetInt32()
                    : 0;

            var data = root.GetProperty("data");
            var responseCount = data.GetArrayLength();

            var ids = new List<string>();

            foreach (var item in data.EnumerateArray())
            {
                if (!item.TryGetProperty("_id", out var idElement))
                {
                    continue;
                }

                var id = idElement.GetString();

                if (!string.IsNullOrWhiteSpace(id))
                {
                    ids.Add(id);
                }
            }

            stopwatch.Stop();

            using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });

            if (responseCount != ids.Count) {
                _logger.LogWarning("Retrieved {ValidIdCount} valid report IDs from {ReturnedCount} returned records. Total: {TotalCount}, filtered: {FilteredCount}", ids.Count, responseCount, recordsTotal, recordsFiltered);
            }
            else if (stopwatch.ElapsedMilliseconds >= (await _runtimeSettings.GetDiagnosticsAsync()).CarbonXMs) {
                _logger.LogWarning("Retrieved {Count} report IDs from CarbonX, but the operation was slower than expected", ids.Count);
            }
            else {
                _logger.LogInformation("Retrieved {Count} report IDs from CarbonX", ids.Count);
            }

            return ids;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            _logger.LogError(ex, "Failed to retrieve report IDs from CarbonX");

            throw;
        }
        finally
        {
            await page.CloseAsync();
        }
    }

    public async Task<string> GetDataForId(string id)
    {
        var stopwatch = Stopwatch.StartNew();

        _logger.LogDebug("Retrieving report {ReportId}", id);

        var page = await CreatePage();

        try
        {
            await GoToSite(page);
            await EnsureLoggedIn(page);

            var url = _siteSettings.ReportUrl?.Replace("{id}", id);

            if (string.IsNullOrWhiteSpace(url))
            {
                throw new InvalidOperationException(
                    "ReportUrl is not configured.");
            }

            _logger.LogDebug(
                "Navigating to report {ReportId}: {Url}",
                id,
                url);

            await page.GotoAsync(url, new()
            {
                WaitUntil = WaitUntilState.DOMContentLoaded
            });

            await page.WaitForFunctionAsync(
                """
                expectedId => {
                    return window.appdatam &&
                           window.appdatam._id === expectedId;
                }
                """,
                id,
                new PageWaitForFunctionOptions
                {
                    Timeout = 60000
                });

            var json = await page.EvaluateAsync<string>(
                "() => JSON.stringify(window.appdatam)");

            stopwatch.Stop();

            using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            if (stopwatch.ElapsedMilliseconds >= (await _runtimeSettings.GetDiagnosticsAsync()).CarbonXMs) _logger.LogWarning("Retrieved report {ReportId} from CarbonX, but the operation was slower than expected", id);
            else _logger.LogInformation("Retrieved report {ReportId} from CarbonX", id);

            return json;
        }
        catch (TimeoutException ex)
        {
            stopwatch.Stop();

            using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            _logger.LogError(ex, "Timed out retrieving report {ReportId} from CarbonX. Current URL: {Url}", id, page.Url);

            throw;
        }
        catch (Exception ex)
        {
            stopwatch.Stop();

            using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            _logger.LogError(ex, "Failed to retrieve report {ReportId} from CarbonX", id);

            throw;
        }
        finally
        {
            await page.CloseAsync();
        }
    }

    private async Task InitializeBrowser()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_context != null)
            return;

        await _browserLock.WaitAsync();

        try
        {
            if (_context != null)
                return;

            var stopwatch = Stopwatch.StartNew();

            _credentials = await LoadCredentialsAsync();
            _logger.LogInformation("Starting browser with a new isolated session");

            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions {
                Headless = true,
                Channel = "msedge",
                Args = ["--disable-blink-features=AutomationControlled"]
            });
            var context = await _browser.NewContextAsync(new BrowserNewContextOptions {
                ViewportSize = new ViewportSize { Width = 1920, Height = 1080 },
                Locale = "nl-NL",
                TimezoneId = "Europe/Amsterdam",
                UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/135.0.0.0 Safari/537.36"
            });

            await context.AddInitScriptAsync("""Object.defineProperty(navigator, 'webdriver', {get: () => undefined});""");
            _context = context;

            stopwatch.Stop();
            using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
            if (stopwatch.ElapsedMilliseconds >= (await _runtimeSettings.GetDiagnosticsAsync()).CarbonXMs) _logger.LogWarning("Browser started, but initialization was slower than expected");
            else _logger.LogInformation("Browser started");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to start browser");

            await CloseBrowserAsync();
            throw;
        }
        finally
        {
            _browserLock.Release();
        }
    }

    private async Task<IPage> CreatePage()
    {
        await InitializeBrowser();

        var page = await _context!.NewPageAsync();

        _logger.LogDebug("Created browser page");

        return page;
    }

    private async Task GoToSite(IPage page)
    {
        _logger.LogDebug(
            "Navigating to source site {Url}",
            _siteSettings.BaseUrl);

        await page.GotoAsync(_siteSettings.BaseUrl, new()
        {
            WaitUntil = WaitUntilState.DOMContentLoaded
        });

        await RandomDelay();

        _logger.LogDebug("Source site loaded");
    }

    private async Task<CarbonXCredentials> LoadCredentialsAsync()
    {
        await using var scope = _scopeFactory.CreateAsyncScope();
        var credentials = await scope.ServiceProvider.GetRequiredService<ISettingsService>().GetCarbonXCredentialsAsync();

        _logger.LogInformation(
            "CarbonX credentials loaded. Email configured: {HasEmail}, password configured: {HasPassword}",
            !string.IsNullOrWhiteSpace(credentials.Email),
            !string.IsNullOrWhiteSpace(credentials.Password));

        if (string.IsNullOrWhiteSpace(credentials.Email))
            throw new MissingCarbonXCredentialsException("CarbonX e-mailadres is niet ingesteld.");

        if (string.IsNullOrWhiteSpace(credentials.Password))
            throw new MissingCarbonXCredentialsException("CarbonX wachtwoord is niet ingesteld.");

        return new CarbonXCredentials { Email = credentials.Email, Password = credentials.Password };
    }

    private async Task EnsureLoggedIn(IPage page)
    {
        var loginButton = page.Locator("#btn-login");

        if (!await loginButton.IsVisibleAsync())
        {
            _logger.LogDebug("Existing login session detected for the current operation");
            return;
        }

        await _loginLock.WaitAsync();
        try
        {
            await GoToSite(page);
            if (!await loginButton.IsVisibleAsync()) { return; }

            _logger.LogInformation("Login required");
            await Login(page);
        }
        finally
        {
            _loginLock.Release();
        }
    }

    private async Task Login(IPage page)
    {
        var stopwatch = Stopwatch.StartNew();

        _logger.LogInformation("Logging in");
        var credentials = _credentials ?? throw new InvalidOperationException("CarbonX credentials were not loaded.");

        await TypeHumanly(page.Locator("#email"), credentials.Email);
        await RandomDelay();

        await TypeHumanly(page.Locator("#password"), credentials.Password);
        await RandomDelay();

        await page.Mouse.MoveAsync(400, 300);
        await RandomDelay();

        await page.Locator("#btn-login").ClickAsync();
        await page.WaitForLoadStateAsync(LoadState.DOMContentLoaded);
        await RandomDelay();

        stopwatch.Stop();

        using var durationScope = _logger.BeginScope(new Dictionary<string, object> { ["DurationMs"] = stopwatch.ElapsedMilliseconds });
        if (stopwatch.ElapsedMilliseconds >= (await _runtimeSettings.GetDiagnosticsAsync()).CarbonXMs) _logger.LogWarning("CarbonX login completed, but took longer than expected");
        else _logger.LogInformation("CarbonX login completed");
    }

    private async Task TypeHumanly(
        ILocator locator,
        string text)
    {
        await locator.ClickAsync();

        await locator.PressSequentiallyAsync(text, new()
        {
            Delay = Random.Shared.Next(50, 120)
        });
    }

    private async Task RandomDelay(
        int min = 300,
        int max = 1200)
    {
        await Task.Delay(
            Random.Shared.Next(min, max));
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) { return; }

        _disposed = true;
        await CloseBrowserAsync();
        _browserLock.Dispose();
        _loginLock.Dispose();
        _logger.LogInformation("Browser disposed");
    }

    private async Task CloseBrowserAsync()
    {
        if (_context != null)
        {
            try { await _context.CloseAsync(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Failed to close browser context"); }
            finally { _context = null; }
        }

        if (_browser != null)
        {
            try { await _browser.CloseAsync(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Failed to close browser"); }
            finally { _browser = null; }
        }

        if (_playwright != null)
        {
            try { _playwright.Dispose(); }
            catch (Exception ex) { _logger.LogWarning(ex, "Failed to dispose Playwright"); }
            finally { _playwright = null; }
        }

        _credentials = null;
    }
}
