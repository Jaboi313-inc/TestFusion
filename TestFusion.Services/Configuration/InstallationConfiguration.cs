using Microsoft.Extensions.Configuration;

namespace TestFusion.Services.Configuration;

public static class InstallationConfiguration {
    public const string UseSharedConfigurationKey = "InstallationSettings:UseSharedConfiguration";
    private const string ConnectionKey = "ConnectionStrings:PostGresConnection";
    private const string KeysPathKey = "StorageSettings:DataProtectionKeysPath";
    private const string LogsPathKey = "StorageSettings:LogDirectory";

    public static string GetFilePath() => GetFilePath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData));

    public static string GetFilePath(string commonApplicationData) {
        if (!Path.IsPathFullyQualified(commonApplicationData)) {
            throw new InvalidOperationException("The common application data directory is not available.");
        }
        return Path.Combine(commonApplicationData, "TestFusion", "installation.json");
    }

    public static bool LoadForDesktop(IConfigurationBuilder configuration, string? solutionDirectory, string filePath) {
        if (solutionDirectory != null) { return false; }

        try {
            Load(configuration, filePath);
            return true;
        }
        catch (FileNotFoundException) { return false; }
        catch (DirectoryNotFoundException) { return false; }
    }

    public static void Load(IConfigurationBuilder configuration, string filePath) {
        using var stream = File.OpenRead(filePath);
        var source = new ConfigurationBuilder().AddJsonStream(stream).Build();
        var connectionString = GetRequiredValue(source, ConnectionKey);
        var keysPath = GetRequiredPath(source, KeysPathKey);
        var logsPath = GetRequiredPath(source, LogsPathKey);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (keysPath.Equals(logsPath, comparison) ||
            keysPath.StartsWith(logsPath + Path.DirectorySeparatorChar, comparison) ||
            logsPath.StartsWith(keysPath + Path.DirectorySeparatorChar, comparison)) {
            throw new InvalidOperationException("The shared keys and logs directories must not overlap.");
        }

        var configurationPath = Path.GetFullPath(filePath);
        if (configurationPath.StartsWith(keysPath + Path.DirectorySeparatorChar, comparison) ||
            configurationPath.StartsWith(logsPath + Path.DirectorySeparatorChar, comparison)) {
            throw new InvalidOperationException("The installation configuration must not be inside a writable keys or logs directory.");
        }

        configuration.AddInMemoryCollection(new Dictionary<string, string?> {
            [ConnectionKey] = connectionString,
            [KeysPathKey] = keysPath,
            [LogsPathKey] = logsPath
        });
    }

    private static string GetRequiredValue(IConfiguration source, string key) {
        var value = source[key];
        if (string.IsNullOrWhiteSpace(value)) { throw new InvalidOperationException($"Installation configuration requires '{key}'."); }
        return value;
    }

    private static string GetRequiredPath(IConfiguration source, string key) {
        var path = GetRequiredValue(source, key);
        if (!Path.IsPathFullyQualified(path)) { throw new InvalidOperationException($"'{key}' must be an absolute path."); }

        var fullPath = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (fullPath == Path.GetPathRoot(fullPath)) { throw new InvalidOperationException($"'{key}' must be a dedicated storage directory."); }
        return fullPath;
    }
}
