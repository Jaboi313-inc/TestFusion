using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using TestFusion.Services.Services;

namespace TestFusion.Web.Middleware;

public sealed class DatabaseUnavailableMiddleware(RequestDelegate next, ILogger<DatabaseUnavailableMiddleware> logger) {
    public const string ErrorHeader = "X-TestFusion-Database-Unavailable";

    public async Task InvokeAsync(HttpContext context, LinkGenerator links, IActionResultExecutor<ViewResult> views) {
        try {
            await next(context);
        } catch (Exception exception) when (!context.RequestAborted.IsCancellationRequested && !context.Response.HasStarted && DatabaseConnectionFailure.IsUnavailable(exception)) {
            logger.LogWarning(exception, "Database unavailable during {Method} {Path}", context.Request.Method, context.Request.Path);
            var controller = context.Request.RouteValues["controller"]?.ToString();
            var action = context.Request.RouteValues["action"]?.ToString();
            var isReadPage = HttpMethods.IsGet(context.Request.Method) && string.Equals(action, "Index", StringComparison.OrdinalIgnoreCase);
            var destination = controller?.ToLowerInvariant() switch {
                "settings" => "Settings",
                "debug" => "Debug",
                "analysis" when isReadPage => "Analysis",
                _ => "Home"
            };
            var retryUrl = links.GetPathByAction(context, "Index", destination) ?? context.Request.PathBase.Add(new PathString("/")).Value!;
            if (isReadPage && string.Equals(controller, destination, StringComparison.OrdinalIgnoreCase)) { retryUrl += context.Request.QueryString; }

            context.Response.Clear();
            context.Response.Headers.CacheControl = "no-store";
            context.Response.Headers[ErrorHeader] = "1";
            var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary()) {
                ["DatabaseUnavailable"] = true,
                ["RetryUrl"] = retryUrl
            };
            var result = new ViewResult {
                ViewName = "~/Views/Shared/DatabaseUnavailable.cshtml",
                StatusCode = StatusCodes.Status503ServiceUnavailable,
                ViewData = viewData
            };
            await views.ExecuteAsync(new ActionContext(context, context.GetRouteData(), new ActionDescriptor()), result);
        }
    }
}
