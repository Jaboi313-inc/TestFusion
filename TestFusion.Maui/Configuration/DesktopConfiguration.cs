using Microsoft.Extensions.Configuration;
using Microsoft.Maui.Storage;
using TestFusion.Services.Configuration;

namespace TestFusion.Maui.Configuration;

internal static class DesktopConfiguration {
    public static void Load(ConfigurationManager configuration) {
        var assembly = typeof(DesktopConfiguration).Assembly;
        using var stream = assembly.GetManifestResourceStream("TestFusion.Maui.appsettings.json")
            ?? throw new InvalidOperationException("Desktop configuration was not found.");

        configuration.AddJsonStream(stream);

#if DEBUG
        configuration.AddUserSecrets(assembly, optional: true);
#endif

        configuration.AddEnvironmentVariables();
        InstallationConfiguration.LoadForDesktop(configuration, FindSolutionDirectory(), InstallationConfiguration.GetFilePath());
    }

    public static string GetDataProtectionKeysPath(IConfiguration configuration) {
        var configuredPath = configuration["StorageSettings:DataProtectionKeysPath"];

        if (!string.IsNullOrWhiteSpace(configuredPath)) {
            if (!Path.IsPathFullyQualified(configuredPath)) {
                throw new InvalidOperationException("StorageSettings:DataProtectionKeysPath must be an absolute path.");
            }

            return Directory.CreateDirectory(configuredPath).FullName;
        }

        var root = FindSolutionDirectory();
        if (root != null) { return Directory.CreateDirectory(Path.Combine(root, "DataProtectionKeys")).FullName; }

        throw new InvalidOperationException("Install TestFusion or set StorageSettings:DataProtectionKeysPath to the shared TestFusion keys directory.");
    }

    public static string GetLogDirectory(IConfiguration configuration) {
        var configuredPath = configuration["StorageSettings:LogDirectory"];
        if (!string.IsNullOrWhiteSpace(configuredPath)) {
            if (!Path.IsPathFullyQualified(configuredPath)) { throw new InvalidOperationException("StorageSettings:LogDirectory must be an absolute path."); }
            return configuredPath;
        }
        return Path.Combine(FindSolutionDirectory() ?? FileSystem.AppDataDirectory, "logs");
    }

    private static string? FindSolutionDirectory() {
        for (DirectoryInfo? directory = new(AppContext.BaseDirectory); directory != null; directory = directory.Parent) {
            if (File.Exists(Path.Combine(directory.FullName, "TestFusion.slnx"))) { return directory.FullName; }
        }
        return null;
    }
}
