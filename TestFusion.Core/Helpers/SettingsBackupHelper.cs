using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using TestFusion.Core.Models;
using static TestFusion.Core.Helpers.NavigationSettingsHelper;

namespace TestFusion.Core.Helpers;

public static class SettingsBackupHelper {
    public const int MaxFileBytes = 64 * 1024;

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public static string GetFileName(DateTime dateTime) => $"TestFusion-settings-{dateTime:yyyy-MM-dd-HHmm}.json";

    public static byte[] Export(ApplicationSettings settings) {
        var model = SettingsMapper.ToEditModel(settings, 0, null);
        var navigation = PageNavigationDefaults.Create();
        foreach (var key in navigation.Keys.ToList()) {
            if (model.NavigationPages.TryGetValue(key, out var value) && value != null) { navigation[key] = CopyNavigationSettings(value); }
        }

        // Export only explicitly supported settings. Never serialize the database entity or edit model.
        var backup = new SettingsBackup {
            Worker = model.Worker,
            Diagnostics = model.Diagnostics,
            ShowDebugInformation = model.ShowDebugInformation,
            GroupTestsByBaseName = model.GroupTestsByBaseName,
            ShowFullySkippedTests = model.ShowFullySkippedTests,
            ShowTestDescriptions = model.ShowTestDescriptions,
            AnalysisValidationEnabled = model.AnalysisValidationEnabled,
            AnalysisValidationDisplayMode = model.AnalysisValidationDisplayMode,
            AnalysisResultIndicatorMode = model.AnalysisResultIndicatorMode,
            MatchCustomerName = model.MatchCustomerName,
            MatchCustomerPhone = model.MatchCustomerPhone,
            MatchCustomerMail = model.MatchCustomerMail,
            MatchCustomerNotes = model.MatchCustomerNotes,
            PdfDefaultLayoutMode = model.PdfDefaultLayoutMode,
            PdfMaxInjectorsPerPage = model.PdfMaxInjectorsPerPage,
            SamePartNumberGroupGapMinutes = settings.SamePartNumberGroupGapMinutes,
            InjectorOverview = model.InjectorOverview,
            ResultLimitSettings = model.ResultLimitSettings,
            NavigationPages = navigation
        };

        Validate(backup);
        return JsonSerializer.SerializeToUtf8Bytes(backup, JsonOptions);
    }

    public static async Task<SettingsBackup> ReadAsync(Stream stream, CancellationToken cancellationToken = default) {
        using var buffer = new MemoryStream();
        var chunk = new byte[4096];
        int count;
        while ((count = await stream.ReadAsync(chunk.AsMemory(), cancellationToken)) > 0) {
            if (buffer.Length + count > MaxFileBytes) { throw new SettingsBackupException("SettingsBackupFileTooLarge"); }
            buffer.Write(chunk, 0, count);
        }

        var bytes = buffer.ToArray();
        var offset = bytes.AsSpan().StartsWith(new byte[] { 0xEF, 0xBB, 0xBF }) ? 3 : 0;
        try {
            using var document = JsonDocument.Parse(bytes.AsMemory(offset), new JsonDocumentOptions { MaxDepth = 16 });
            var root = document.RootElement;
            RejectDuplicateProperties(root);
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("version", out var version) ||
                version.ValueKind != JsonValueKind.Number || !version.TryGetInt32(out var number)) {
                throw new SettingsBackupException("SettingsBackupInvalid");
            }
            if (number != SettingsBackup.CurrentVersion) { throw new SettingsBackupException("SettingsBackupVersionUnsupported"); }

            var backup = root.Deserialize<SettingsBackup>(JsonOptions) ?? throw new SettingsBackupException("SettingsBackupInvalid");
            Validate(backup);
            return backup;
        } catch (JsonException) {
            throw new SettingsBackupException("SettingsBackupInvalid");
        }
    }

    public static void Apply(ApplicationSettings settings, SettingsBackup backup) {
        var model = Validate(backup);
        SettingsMapper.ApplyGeneralSettings(settings, model, backup.SamePartNumberGroupGapMinutes);

        // A disabled Worker still has saved interval and limit values that must round-trip.
        settings.DataFetchingIntervalMinutes = backup.Worker.IntervalMinutes;
        settings.AutomaticMaxReportsPerSync = backup.Worker.AutomaticMaxReportsPerSync;
        settings.ShowDebugInformation = backup.ShowDebugInformation;
        settings.WorkerHeartbeatSeconds = backup.Diagnostics.HeartbeatSeconds;
        settings.LogRetentionDays = backup.Diagnostics.RetentionDays;
        settings.SlowRequestMs = backup.Diagnostics.RequestMs;
        settings.SlowAnalysisMs = backup.Diagnostics.AnalysisMs;
        settings.SlowPdfGenerationMs = backup.Diagnostics.PdfGenerationMs;
        settings.SlowCarbonXMs = backup.Diagnostics.CarbonXMs;
        settings.SlowSynchronizationMs = backup.Diagnostics.SynchronizationMs;
        settings.ResultLimitSettingsJson = ResultLimitSettings.ToJson(backup.ResultLimitSettings);
        settings.PageNavigationSettingsJson = SerializeNavigationPages(backup.NavigationPages);

        // CarbonX credentials, database identity and all other installation-specific values are untouched.
    }

    private static SettingsViewModel Validate(SettingsBackup backup) {
        if (backup.Version != SettingsBackup.CurrentVersion) { throw new SettingsBackupException("SettingsBackupVersionUnsupported"); }
        if (backup.Worker == null || backup.Diagnostics == null || backup.InjectorOverview == null || backup.ResultLimitSettings == null || backup.NavigationPages == null) {
            throw new SettingsBackupException("SettingsBackupInvalid");
        }

        var defaults = PageNavigationDefaults.Create();
        if (backup.NavigationPages.Count != defaults.Count ||
            defaults.Keys.Any(key => !backup.NavigationPages.TryGetValue(key, out var value) || value == null) ||
            !Enum.IsDefined(backup.AnalysisValidationDisplayMode) || !Enum.IsDefined(backup.AnalysisResultIndicatorMode) ||
            !Enum.IsDefined(backup.PdfDefaultLayoutMode)) {
            throw new SettingsBackupException("SettingsBackupInvalid");
        }

        var model = new SettingsViewModel {
            Worker = backup.Worker,
            Diagnostics = backup.Diagnostics,
            ShowDebugInformation = backup.ShowDebugInformation,
            GroupTestsByBaseName = backup.GroupTestsByBaseName,
            ShowFullySkippedTests = backup.ShowFullySkippedTests,
            ShowTestDescriptions = backup.ShowTestDescriptions,
            AnalysisValidationEnabled = backup.AnalysisValidationEnabled,
            AnalysisValidationDisplayMode = backup.AnalysisValidationDisplayMode,
            AnalysisResultIndicatorMode = backup.AnalysisResultIndicatorMode,
            MatchCustomerName = backup.MatchCustomerName,
            MatchCustomerPhone = backup.MatchCustomerPhone,
            MatchCustomerMail = backup.MatchCustomerMail,
            MatchCustomerNotes = backup.MatchCustomerNotes,
            PdfDefaultLayoutMode = backup.PdfDefaultLayoutMode,
            PdfMaxInjectorsPerPage = backup.PdfMaxInjectorsPerPage,
            SamePartNumberGroupGapValue = backup.SamePartNumberGroupGapMinutes,
            SamePartNumberGroupGapUnit = TestSelectionTimeUnit.Minutes,
            InjectorOverview = backup.InjectorOverview,
            ResultLimitSettings = backup.ResultLimitSettings,
            NavigationPages = backup.NavigationPages
        };

        if (!Validator.TryValidateObject(backup.Worker, new ValidationContext(backup.Worker), null, true) ||
            !Validator.TryValidateObject(backup.Diagnostics, new ValidationContext(backup.Diagnostics), null, true) ||
            SettingsValidationHelper.Validate(model).Count != 0) {
            throw new SettingsBackupException("SettingsBackupValuesInvalid");
        }
        return model;
    }

    private static void RejectDuplicateProperties(JsonElement element) {
        if (element.ValueKind == JsonValueKind.Object) {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in element.EnumerateObject()) {
                if (!names.Add(property.Name)) { throw new SettingsBackupException("SettingsBackupInvalid"); }
                RejectDuplicateProperties(property.Value);
            }
        } else if (element.ValueKind == JsonValueKind.Array) {
            foreach (var item in element.EnumerateArray()) { RejectDuplicateProperties(item); }
        }
    }

    private static JsonSerializerOptions CreateJsonOptions() {
        var resolver = new DefaultJsonTypeInfoResolver();
        resolver.Modifiers.Add(typeInfo => {
            if (typeInfo.Kind != JsonTypeInfoKind.Object) { return; }
            foreach (var property in typeInfo.Properties) {
                if (property.Set != null) { property.IsRequired = true; }
            }
        });

        return new JsonSerializerOptions {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            MaxDepth = 16,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            TypeInfoResolver = resolver,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) }
        };
    }
}
