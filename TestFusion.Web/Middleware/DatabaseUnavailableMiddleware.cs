using System.Globalization;
using System.Text.Encodings.Web;
using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Services.Services;

namespace TestFusion.Web.Middleware;

public sealed class DatabaseUnavailableMiddleware(RequestDelegate next, ILogger<DatabaseUnavailableMiddleware> logger) {
    public const string ErrorHeader = "X-TestFusion-Database-Unavailable";

    public async Task InvokeAsync(HttpContext context, IDatabaseConnectionCheck connection, IStringLocalizer<SharedResource> localizer) {
        try {
            var controller = context.Request.RouteValues["controller"]?.ToString();
            var action = context.Request.RouteValues["action"]?.ToString();
            if (HttpMethods.IsGet(context.Request.Method) && IsDatabasePage(controller, action) && !await connection.CanConnectAsync(context.RequestAborted)) {
                logger.LogWarning("Database unavailable while opening {Page}", context.Request.Path);
                await WriteUnavailableAsync(context, localizer);
                return;
            }

            await next(context);
        } catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested && !context.Response.HasStarted && DatabaseConnectionFailure.IsUnavailable(exception)) {
            logger.LogWarning(exception, "Database unavailable during {Method} {Path}", context.Request.Method, context.Request.Path);
            await WriteUnavailableAsync(context, localizer);
        }
    }

    private static bool IsDatabasePage(string? controller, string? action) =>
        string.Equals(action, "Index", StringComparison.OrdinalIgnoreCase)
        && controller?.ToLowerInvariant() is "home" or "settings" or "analysis" or "debug";

    private static async Task WriteUnavailableAsync(HttpContext context, IStringLocalizer<SharedResource> localizer) {
        var controller = context.Request.RouteValues["controller"]?.ToString();
        var action = context.Request.RouteValues["action"]?.ToString();
        var isReadPage = HttpMethods.IsGet(context.Request.Method) && IsDatabasePage(controller, action);
        var destination = controller?.ToLowerInvariant() switch {
            "settings" => "Settings",
            "debug" => "Debug",
            "analysis" when isReadPage => "Analysis",
            _ => "Home"
        };
        var retryUrl = context.Request.PathBase.Add(new PathString($"/{destination}/Index")).ToUriComponent();
        if (isReadPage && string.Equals(controller, destination, StringComparison.OrdinalIgnoreCase)) { retryUrl += context.Request.QueryString.ToUriComponent(); }

        var homeUrl = context.Request.PathBase.Add(new PathString("/")).ToUriComponent();
        var cssUrl = context.Request.PathBase.Add(new PathString("/css/site.css")).ToUriComponent();
        var navCssUrl = context.Request.PathBase.Add(new PathString("/css/nav-bar.css")).ToUriComponent();
        var siteJsUrl = context.Request.PathBase.Add(new PathString("/js/site.js")).ToUriComponent();
        var settingsUrl = context.Request.PathBase.Add(new PathString("/Settings/Index")).ToUriComponent() + "?returnUrl=" + Uri.EscapeDataString(retryUrl);
        var languageUrl = context.Request.PathBase.Add(new PathString("/Language/SetLanguage")).ToUriComponent();
        var isDutch = CultureInfo.CurrentUICulture.Name.StartsWith("nl", StringComparison.OrdinalIgnoreCase);
        var dutchSelected = isDutch ? " selected" : string.Empty;
        var englishSelected = isDutch ? string.Empty : " selected";
        var encode = HtmlEncoder.Default;
        var html = $"""
            <!DOCTYPE html>
            <html lang="{encode.Encode(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName)}">
            <head>
                <meta charset="utf-8">
                <meta name="viewport" content="width=device-width, initial-scale=1">
                <title>TestFusion</title>
                <link rel="stylesheet" href="{encode.Encode(cssUrl)}">
                <link rel="stylesheet" href="{encode.Encode(navCssUrl)}">
            </head>
            <body>
                <header>
                    <nav class="nav-bar">
                        <a id="nav-home" href="{encode.Encode(homeUrl)}">{encode.Encode(localizer["AppName"].Value)}</a>
                        <div class="nav-right">
                            <a id="nav-settings" href="{encode.Encode(settingsUrl)}">{encode.Encode(localizer["Settings"].Value)}</a>
                            <form id="language-form" action="{encode.Encode(languageUrl)}" method="post">
                                <input type="hidden" name="returnUrl" value="{encode.Encode(retryUrl)}">
                                <select name="culture" class="language-select" data-submit-on-change>
                                    <option value="nl-NL"{dutchSelected}>NL</option>
                                    <option value="en-US"{englishSelected}>EN</option>
                                </select>
                            </form>
                        </div>
                    </nav>
                </header>
                <main>
                    <section class="database-connection-error" role="alert">
                        <strong>{encode.Encode(localizer["DatabaseConnectionUnavailable"].Value)}</strong>
                        <p>{encode.Encode(localizer["DatabaseConnectionHint"].Value)}</p>
                        <a class="btn" href="{encode.Encode(retryUrl)}">{encode.Encode(localizer["ButtonRetryConnection"].Value)}</a>
                    </section>
                </main>
                <script src="{encode.Encode(siteJsUrl)}"></script>
            </body>
            </html>
            """;

        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers[ErrorHeader] = "1";
        await context.Response.WriteAsync(html, context.RequestAborted);
    }
}
