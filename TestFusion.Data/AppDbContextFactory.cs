using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace TestFusion.Data;

public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext> {
    public const string MigrationConfigurationVariable = "TESTFUSION_MIGRATION_CONFIGURATION";

    public AppDbContext CreateDbContext(string[] args) {
        var installationPath = Environment.GetEnvironmentVariable(MigrationConfigurationVariable);
        var connectionString = GetConnectionString(installationPath);
        var options = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(connectionString).Options;

        return new AppDbContext(options);
    }

    private static string? GetConnectionString(string? installationPath) {
        if (!string.IsNullOrWhiteSpace(installationPath)) {
            if (!Path.IsPathFullyQualified(installationPath)) {
                throw new InvalidOperationException("The migration configuration must use an absolute file path.");
            }

            var configuration = new ConfigurationBuilder().AddJsonFile(installationPath, optional: false).Build();
            var connectionString = configuration.GetConnectionString("PostGresConnection");
            if (string.IsNullOrWhiteSpace(connectionString)) {
                throw new InvalidOperationException("The migration configuration requires ConnectionStrings:PostGresConnection.");
            }
            return connectionString;
        }

        return new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.json", optional: true)
            .AddJsonFile("../TestFusion.Web/appsettings.json", optional: true)
            .Build().GetConnectionString("PostGresConnection");
    }
}
