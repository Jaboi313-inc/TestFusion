using Microsoft.Extensions.Configuration;

namespace TestFusion.Tests.Services;

public class WorkerStoragePathsTests {
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "TestFusion");

    [Fact]
    public void Resolve_ConsoleMode_UsesExistingSharedDirectories() {
        var configuration = new ConfigurationBuilder().Build();
        var paths = WorkerStoragePaths.Resolve(configuration, Path.Combine(Root, "TestFusion.Worker"), false);

        Assert.Equal(Path.Combine(Root, "DataProtectionKeys"), paths.DataProtectionKeysPath);
        Assert.Equal(Path.Combine(Root, "logs"), paths.LogDirectory);
        Assert.Equal(Path.Combine(Root, "TestFusion.Worker", "playwright-session"), paths.SessionPath);
    }

    [Fact]
    public void Resolve_ServiceMode_UsesConfiguredDirectories() {
        var settings = CreateSettings();
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        var paths = WorkerStoragePaths.Resolve(configuration, Path.Combine(Root, "installed"), true);

        Assert.Equal(settings["StorageSettings:DataProtectionKeysPath"], paths.DataProtectionKeysPath);
        Assert.Equal(settings["StorageSettings:LogDirectory"], paths.LogDirectory);
        Assert.Equal(settings["SiteSettings:SessionPath"], paths.SessionPath);
    }

    [Theory]
    [InlineData("StorageSettings:DataProtectionKeysPath")]
    [InlineData("StorageSettings:LogDirectory")]
    [InlineData("SiteSettings:SessionPath")]
    public void Resolve_ServiceMode_RejectsMissingPath(string key) {
        var settings = CreateSettings();
        settings.Remove(key);
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        var exception = Assert.Throws<InvalidOperationException>(() => WorkerStoragePaths.Resolve(configuration, Root, true));

        Assert.Contains(key, exception.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Resolve_RejectsRelativeConfiguredPaths(bool isWindowsService) {
        var settings = CreateSettings();
        settings["SiteSettings:SessionPath"] = "playwright-session";
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();

        Assert.Throws<InvalidOperationException>(() => WorkerStoragePaths.Resolve(configuration, Root, isWindowsService));
    }

    private static Dictionary<string, string?> CreateSettings() => new() {
        ["StorageSettings:DataProtectionKeysPath"] = Path.Combine(Root, "DataProtectionKeys"),
        ["StorageSettings:LogDirectory"] = Path.Combine(Root, "logs"),
        ["SiteSettings:SessionPath"] = Path.Combine(Root, "service-session")
    };
}
