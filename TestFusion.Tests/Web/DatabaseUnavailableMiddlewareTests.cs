using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;
using TestFusion.Core.Interfaces;
using TestFusion.Tests.Helpers;
using TestFusion.Web.Middleware;

namespace TestFusion.Tests.Web;

public class DatabaseUnavailableMiddlewareTests {
    [Theory]
    [InlineData("Home")]
    [InlineData("Settings")]
    [InlineData("Analysis")]
    [InlineData("Debug")]
    public async Task GetIndex_WhenDatabaseUnavailable_ReturnsIndependentRetryPage(string controller) {
        var connection = new ConnectionCheck(false);
        var context = CreateContext(controller, "Index", HttpMethods.Get);
        context.Request.PathBase = "/testfusion";
        context.Request.QueryString = new QueryString("?resultLimit=50&brand=Bosch");
        var middleware = new DatabaseUnavailableMiddleware(_ => throw new InvalidOperationException("Controller must not run when offline"), NullLogger<DatabaseUnavailableMiddleware>.Instance);

        await middleware.InvokeAsync(context, connection, new TestStringLocalizer());

        Assert.Equal(1, connection.Calls);
        Assert.Equal(503, context.Response.StatusCode);
        Assert.Equal("1", context.Response.Headers[DatabaseUnavailableMiddleware.ErrorHeader].ToString());
        Assert.Equal("text/html; charset=utf-8", context.Response.ContentType);
        var html = ReadBody(context);
        Assert.Contains("DatabaseConnectionUnavailable", html);
        Assert.Contains("ButtonRetryConnection", html);
        Assert.Contains($"href=\"/testfusion/{controller}/Index?resultLimit=50&amp;brand=Bosch\"", html);
        Assert.Contains("id=\"nav-settings\" href=\"/testfusion/Settings/Index?returnUrl=", html);
        Assert.Contains("id=\"language-form\" action=\"/testfusion/Language/SetLanguage\" method=\"post\"", html);
        Assert.Contains($"name=\"returnUrl\" value=\"/testfusion/{controller}/Index?resultLimit=50&amp;brand=Bosch\"", html);
        Assert.Contains("src=\"/testfusion/js/site.js\"", html);
    }

    [Theory]
    [InlineData("nl-NL")]
    [InlineData("en-US")]
    public async Task OfflinePage_UsesCurrentLanguage(string culture) {
        var previous = System.Globalization.CultureInfo.CurrentUICulture;
        try {
            System.Globalization.CultureInfo.CurrentUICulture = new System.Globalization.CultureInfo(culture);
            var context = CreateContext("Home", "Index", HttpMethods.Get);
            var middleware = new DatabaseUnavailableMiddleware(_ => Task.CompletedTask, NullLogger<DatabaseUnavailableMiddleware>.Instance);
            await middleware.InvokeAsync(context, new ConnectionCheck(false), new TestStringLocalizer());

            var html = ReadBody(context);
            Assert.Contains($"value=\"{culture}\" selected", html);
            Assert.Contains($"value=\"{(culture == "nl-NL" ? "en-US" : "nl-NL")}\">", html);
        } finally { System.Globalization.CultureInfo.CurrentUICulture = previous; }
    }

    [Fact]
    public async Task GetIndex_AfterDatabaseRecovers_RunsController() {
        var connection = new ConnectionCheck(true);
        var context = CreateContext("Home", "Index", HttpMethods.Get);
        var calls = 0;
        var middleware = new DatabaseUnavailableMiddleware(_ => { calls++; return Task.CompletedTask; }, NullLogger<DatabaseUnavailableMiddleware>.Instance);

        await middleware.InvokeAsync(context, connection, new TestStringLocalizer());

        Assert.Equal(1, connection.Calls);
        Assert.Equal(1, calls);
        Assert.Equal(200, context.Response.StatusCode);
    }

    [Fact]
    public async Task Post_WhenDatabaseUnavailable_RetryDoesNotResubmitWrite() {
        var connection = new ConnectionCheck(false);
        var context = CreateContext("Debug", "ClearTestReports", HttpMethods.Post);
        var middleware = new DatabaseUnavailableMiddleware(_ => throw new NpgsqlException("Connection failed"), NullLogger<DatabaseUnavailableMiddleware>.Instance);

        await middleware.InvokeAsync(context, connection, new TestStringLocalizer());

        Assert.Equal(0, connection.Calls);
        Assert.Equal(503, context.Response.StatusCode);
        Assert.Contains("href=\"/Debug/Index\"", ReadBody(context));
        Assert.DoesNotContain("ClearTestReports", ReadBody(context));
    }

    [Theory]
    [InlineData("DatabaseConnection", "Check")]
    [InlineData("Home", "SynchronizationStatus")]
    public async Task HealthRequests_AreNotBlockedByPreflight(string controller, string action) {
        var connection = new ConnectionCheck(false);
        var context = CreateContext(controller, action, HttpMethods.Get);
        var calls = 0;
        var middleware = new DatabaseUnavailableMiddleware(_ => { calls++; return Task.CompletedTask; }, NullLogger<DatabaseUnavailableMiddleware>.Instance);

        await middleware.InvokeAsync(context, connection, new TestStringLocalizer());

        Assert.Equal(0, connection.Calls);
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task UnrelatedErrors_AreNotReportedAsDatabaseUnavailable() {
        var context = CreateContext("Home", "Index", HttpMethods.Get);
        var middleware = new DatabaseUnavailableMiddleware(_ => throw new InvalidOperationException("Other error"), NullLogger<DatabaseUnavailableMiddleware>.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => middleware.InvokeAsync(context, new ConnectionCheck(true), new TestStringLocalizer()));
    }

    private static DefaultHttpContext CreateContext(string controller, string action, string method) {
        var context = new DefaultHttpContext();
        context.Request.Method = method;
        context.Request.RouteValues["controller"] = controller;
        context.Request.RouteValues["action"] = action;
        context.Response.Body = new MemoryStream();
        return context;
    }

    private static string ReadBody(HttpContext context) => System.Text.Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());

    private sealed class ConnectionCheck(bool connected) : IDatabaseConnectionCheck {
        public int Calls { get; private set; }
        public Task<bool> CanConnectAsync(CancellationToken cancellationToken = default) {
            Calls++;
            return Task.FromResult(connected);
        }
    }
}
