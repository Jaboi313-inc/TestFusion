using System.Text.Json;
using Microsoft.Extensions.Configuration;
using TestFusion.Services.Configuration;

namespace TestFusion.Tests.Services;

public class InstallationConfigurationTests : IDisposable {
    private readonly string _root = Path.Combine(Path.GetTempPath(), "TestFusion-installation-tests", Guid.NewGuid().ToString("N"));
    private string ConfigurationPath => InstallationConfiguration.GetFilePath(_root);

    [Fact]
    public void GetFilePath_UsesSharedApplicationData() {
        Assert.Equal(Path.Combine(_root, "TestFusion", "installation.json"), ConfigurationPath);
    }

    [Fact]
    public void Load_OverridesOnlySharedSettings() {
        var settings = CreateSettings();
        settings["SiteSettings:SessionPath"] = "ignored";
        settings["SiteSettings:BaseUrl"] = "ignored";
        WriteConfiguration(settings);

        var configuration = CreateConfiguration();
        InstallationConfiguration.Load(configuration, ConfigurationPath);

        Assert.Equal(settings["ConnectionStrings:PostGresConnection"], configuration.GetConnectionString("PostGresConnection"));
        Assert.Equal(settings["StorageSettings:DataProtectionKeysPath"], configuration["StorageSettings:DataProtectionKeysPath"]);
        Assert.Equal(settings["StorageSettings:LogDirectory"], configuration["StorageSettings:LogDirectory"]);
        Assert.Equal("private-session", configuration["SiteSettings:SessionPath"]);
        Assert.Equal("https://example.test", configuration["SiteSettings:BaseUrl"]);
    }

    [Fact]
    public void LoadForDesktop_OutsideRepository_LoadsInstallationConfiguration() {
        WriteConfiguration(CreateSettings());
        var configuration = CreateConfiguration();

        Assert.True(InstallationConfiguration.LoadForDesktop(configuration, null, ConfigurationPath));
        Assert.Equal("Host=localhost;Database=installed", configuration.GetConnectionString("PostGresConnection"));
    }

    [Fact]
    public void LoadForDesktop_InsideRepository_PreservesDevelopmentSettings() {
        WriteConfiguration(CreateSettings());
        var configuration = CreateConfiguration();

        Assert.False(InstallationConfiguration.LoadForDesktop(configuration, _root, ConfigurationPath));
        Assert.Equal("Host=localhost;Database=development", configuration.GetConnectionString("PostGresConnection"));
    }

    [Fact]
    public void LoadForDesktop_MissingFile_PreservesExistingConfiguration() {
        var configuration = CreateConfiguration();

        Assert.False(InstallationConfiguration.LoadForDesktop(configuration, null, ConfigurationPath));
        Assert.Equal("Host=localhost;Database=development", configuration.GetConnectionString("PostGresConnection"));
    }

    [Fact]
    public void LoadForDesktop_InvalidFile_DoesNotFallBackToDevelopmentSettings() {
        var settings = CreateSettings();
        settings.Remove("ConnectionStrings:PostGresConnection");
        WriteConfiguration(settings);
        var configuration = CreateConfiguration();

        Assert.Throws<InvalidOperationException>(() => InstallationConfiguration.LoadForDesktop(configuration, null, ConfigurationPath));
        Assert.Equal("Host=localhost;Database=development", configuration.GetConnectionString("PostGresConnection"));
    }

    [Theory]
    [InlineData("ConnectionStrings:PostGresConnection")]
    [InlineData("StorageSettings:DataProtectionKeysPath")]
    [InlineData("StorageSettings:LogDirectory")]
    public void Load_RejectsMissingRequiredValues(string key) {
        var settings = CreateSettings();
        settings.Remove(key);
        WriteConfiguration(settings);

        var exception = Assert.Throws<InvalidOperationException>(() => InstallationConfiguration.Load(CreateConfiguration(), ConfigurationPath));

        Assert.Contains(key, exception.Message);
    }

    [Theory]
    [InlineData("StorageSettings:DataProtectionKeysPath")]
    [InlineData("StorageSettings:LogDirectory")]
    public void Load_RejectsRelativePaths(string key) {
        var settings = CreateSettings();
        settings[key] = "relative";
        WriteConfiguration(settings);

        Assert.Throws<InvalidOperationException>(() => InstallationConfiguration.Load(CreateConfiguration(), ConfigurationPath));
    }

    [Fact]
    public void Load_RejectsOverlappingDirectories() {
        var settings = CreateSettings();
        settings["StorageSettings:LogDirectory"] = Path.Combine(settings["StorageSettings:DataProtectionKeysPath"]!, "logs");
        WriteConfiguration(settings);

        Assert.Throws<InvalidOperationException>(() => InstallationConfiguration.Load(CreateConfiguration(), ConfigurationPath));
    }

    [Fact]
    public void Load_RejectsConfigurationInsideWritableStorageDirectory() {
        var settings = CreateSettings();
        settings["StorageSettings:LogDirectory"] = Path.GetDirectoryName(ConfigurationPath);
        WriteConfiguration(settings);

        Assert.Throws<InvalidOperationException>(() => InstallationConfiguration.Load(CreateConfiguration(), ConfigurationPath));
    }

    [Fact]
    public void Load_WorkerPathsMatchDesktopPaths_BrowserSessionRemainsSeparate() {
        WriteConfiguration(CreateSettings());
        var desktop = CreateConfiguration();
        var worker = CreateConfiguration();
        worker["SiteSettings:SessionPath"] = Path.Combine(_root, "ServiceSession");

        InstallationConfiguration.LoadForDesktop(desktop, null, ConfigurationPath);
        InstallationConfiguration.Load(worker, ConfigurationPath);
        var paths = WorkerStoragePaths.Resolve(worker, Path.Combine(_root, "Worker"), true);

        Assert.Equal(desktop.GetConnectionString("PostGresConnection"), worker.GetConnectionString("PostGresConnection"));
        Assert.Equal(desktop["StorageSettings:DataProtectionKeysPath"], paths.DataProtectionKeysPath);
        Assert.Equal(desktop["StorageSettings:LogDirectory"], paths.LogDirectory);
        Assert.Equal(Path.Combine(_root, "ServiceSession"), paths.SessionPath);
    }

    private Dictionary<string, string?> CreateSettings() => new() {
        ["ConnectionStrings:PostGresConnection"] = "Host=localhost;Database=installed",
        ["StorageSettings:DataProtectionKeysPath"] = Path.Combine(_root, "DataProtectionKeys"),
        ["StorageSettings:LogDirectory"] = Path.Combine(_root, "logs")
    };

    private static ConfigurationManager CreateConfiguration() {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            ["ConnectionStrings:PostGresConnection"] = "Host=localhost;Database=development",
            ["SiteSettings:BaseUrl"] = "https://example.test",
            ["SiteSettings:SessionPath"] = "private-session"
        });
        return configuration;
    }

    private void WriteConfiguration(Dictionary<string, string?> settings) {
        Directory.CreateDirectory(Path.GetDirectoryName(ConfigurationPath)!);
        var sections = settings.GroupBy(entry => entry.Key[..entry.Key.IndexOf(':')])
            .ToDictionary(group => group.Key, group => group.ToDictionary(entry => entry.Key[(entry.Key.IndexOf(':') + 1)..], entry => entry.Value));
        File.WriteAllText(ConfigurationPath, JsonSerializer.Serialize(sections));
    }

    public void Dispose() {
        if (Directory.Exists(_root)) { Directory.Delete(_root, true); }
    }
}
