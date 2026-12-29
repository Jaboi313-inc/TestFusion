using Microsoft.Extensions.Configuration;

public sealed record WorkerStoragePaths(string DataProtectionKeysPath, string LogDirectory, string SessionPath) {
    public static WorkerStoragePaths Resolve(IConfiguration configuration, string contentRootPath, bool isWindowsService) {
        return new WorkerStoragePaths(
            ResolvePath(configuration, "StorageSettings:DataProtectionKeysPath", Path.Combine(contentRootPath, "..", "DataProtectionKeys"), isWindowsService),
            ResolvePath(configuration, "StorageSettings:LogDirectory", Path.Combine(contentRootPath, "..", "logs"), isWindowsService),
            ResolvePath(configuration, "SiteSettings:SessionPath", Path.Combine(contentRootPath, "playwright-session"), isWindowsService));
    }

    private static string ResolvePath(IConfiguration configuration, string key, string fallback, bool isWindowsService) {
        var path = configuration[key];
        if (string.IsNullOrWhiteSpace(path)) {
            if (isWindowsService) { throw new InvalidOperationException($"Windows Service configuration requires '{key}'."); }
            return Path.GetFullPath(fallback);
        }

        if (!Path.IsPathFullyQualified(path)) { throw new InvalidOperationException($"'{key}' must be an absolute path."); }
        return Path.GetFullPath(path);
    }
}
