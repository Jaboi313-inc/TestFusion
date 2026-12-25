using Microsoft.EntityFrameworkCore;
using TestFusion.Data;

namespace TestFusion.Tests.Data;

public class AppDbContextFactoryTests : IDisposable {
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "TestFusion-migration-tests", Guid.NewGuid().ToString("N"));
    private readonly string? _previousConfiguration = Environment.GetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable);

    [Fact]
    public void CreateDbContext_UsesExplicitMigrationConfiguration() {
        var path = WriteConfiguration("""
            {
              "ConnectionStrings": {
                "PostGresConnection": "Host=127.0.0.1;Port=55432;Database=testfusion;Username=testfusion;Password=test"
              }
            }
            """);

        Environment.SetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable, path);
        using var db = new AppDbContextFactory().CreateDbContext([]);

        Assert.Equal("Host=127.0.0.1;Port=55432;Database=testfusion;Username=testfusion;Password=test", db.Database.GetConnectionString());
    }

    [Fact]
    public void CreateDbContext_WithoutInstallationConfiguration_UsesDevelopmentConfiguration() {
        WriteConfiguration("""
            {
              "ConnectionStrings": {
                "PostGresConnection": "Host=localhost;Database=development;Username=test;Password=test"
              }
            }
            """);
        File.Move(Path.Combine(_directory, "configuration.json"), Path.Combine(_directory, "appsettings.json"));
        var previousDirectory = Directory.GetCurrentDirectory();

        try {
            Directory.SetCurrentDirectory(_directory);
            Environment.SetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable, null);
            using var db = new AppDbContextFactory().CreateDbContext([]);

            Assert.Equal("Host=localhost;Database=development;Username=test;Password=test", db.Database.GetConnectionString());
        } finally {
            Directory.SetCurrentDirectory(previousDirectory);
        }
    }

    [Fact]
    public void CreateDbContext_RejectsMissingMigrationConfiguration() {
        Directory.CreateDirectory(_directory);
        Environment.SetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable, Path.Combine(_directory, "missing.json"));

        Assert.Throws<FileNotFoundException>(() => new AppDbContextFactory().CreateDbContext([]));
    }

    [Fact]
    public void CreateDbContext_RejectsMissingConnectionString() {
        Environment.SetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable, WriteConfiguration("{}"));

        Assert.Throws<InvalidOperationException>(() => new AppDbContextFactory().CreateDbContext([]));
    }

    [Fact]
    public void CreateDbContext_RejectsRelativeMigrationConfiguration() {
        Environment.SetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable, "installation.json");

        Assert.Throws<InvalidOperationException>(() => new AppDbContextFactory().CreateDbContext([]));
    }

    private string WriteConfiguration(string json) {
        Directory.CreateDirectory(_directory);
        var path = Path.Combine(_directory, "configuration.json");
        File.WriteAllText(path, json);
        return path;
    }

    public void Dispose() {
        Environment.SetEnvironmentVariable(AppDbContextFactory.MigrationConfigurationVariable, _previousConfiguration);
        if (Directory.Exists(_directory)) { Directory.Delete(_directory, true); }
    }
}
