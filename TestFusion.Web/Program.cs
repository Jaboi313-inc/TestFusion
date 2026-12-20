using TestFusion.Services.Extensions;
using TestFusion.Data.Extensions;
using TestFusion.Services.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Console;
using Serilog;
using Serilog.Formatting.Compact;
using System.Globalization;
using TestFusion.Core;
using TestFusion.Core.Interfaces;
using TestFusion.Web.Data;
using TestFusion.Web.Middleware;

var builder = WebApplication.CreateBuilder(args);

var dataProtectionKeysPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "DataProtectionKeys"));

Directory.CreateDirectory(dataProtectionKeysPath);

builder.Logging.ClearProviders();

builder.Logging.AddSimpleConsole(options => {
    options.SingleLine = true;
    options.TimestampFormat = "dd-MM-yyyy HH:mm:ss ";
    options.UseUtcTimestamp = false;
    options.ColorBehavior = LoggerColorBehavior.Enabled;
});

var logDirectory = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "logs"));

Directory.CreateDirectory(logDirectory);

var fileLogger = new LoggerConfiguration()
    .MinimumLevel.Debug()
    .Enrich.FromLogContext()
    .WriteTo.File(
        new CompactJsonFormatter(),
        Path.Combine(logDirectory, "web-.jsonl"),
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: null,
        flushToDiskInterval: TimeSpan.FromSeconds(1))
    .CreateLogger();

builder.Logging.AddSerilog(fileLogger, dispose: true);

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

var postgresConnection = builder.Configuration.GetConnectionString("PostGresConnection")
    ?? throw new InvalidOperationException("Connection string 'PostGresConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options => options.UseSqlServer(connectionString));
builder.Services.AddTestFusionData(postgresConnection);

builder.Services.AddDatabaseDeveloperPageExceptionFilter();
builder.Services.AddTestFusionServices(builder.Configuration, dataProtectionKeysPath);
builder.Services.AddTestFusionSynchronization(builder.Configuration);
builder.Services.AddHostedService<LogRetentionService>(services => new LogRetentionService(
    services.GetRequiredService<IRuntimeSettingsReader>(), services.GetRequiredService<ILogger<LogRetentionService>>(), logDirectory, "web-"));

builder.Services.AddDefaultIdentity<IdentityUser>(options => {
    options.SignIn.RequireConfirmedAccount = true;
}).AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services
    .AddControllersWithViews()
    .AddViewLocalization()
    .AddDataAnnotationsLocalization(options => {
        options.DataAnnotationLocalizerProvider = (type, factory) => factory.Create(typeof(SharedResource));
    });

builder.Services.AddRazorPages();

var app = builder.Build();

if (app.Environment.IsDevelopment()) {
    app.UseMigrationsEndPoint();
}
else {
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

var supportedCultures = new[] {
    new CultureInfo("nl-NL"),
    new CultureInfo("en-US")
};

var localizationOptions = new RequestLocalizationOptions {
    DefaultRequestCulture = new RequestCulture("nl-NL"),
    SupportedCultures = supportedCultures,
    SupportedUICultures = supportedCultures
};

app.UseRequestLocalization(localizationOptions);

app.UseHttpsRedirection();
app.UseRouting();
app.UseMiddleware<RequestLoggingMiddleware>();
app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapRazorPages().WithStaticAssets();

app.Run();
