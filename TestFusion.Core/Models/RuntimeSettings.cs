using System.ComponentModel.DataAnnotations;

namespace TestFusion.Core.Models;

public sealed class WorkerSettings {
    public const int DefaultIntervalMinutes = 720;
    public const int MaximumIntervalMinutes = 10080;
    public const int DefaultMaxReportsPerSync = 5;

    public bool Enabled { get; set; } = true;

    [Range(1, MaximumIntervalMinutes, ErrorMessage = "SettingsWorkerIntervalInvalid")]
    public int IntervalMinutes { get; set; } = DefaultIntervalMinutes;

    [Range(0, int.MaxValue, ErrorMessage = "SettingsMaxReportsPerSyncInvalid")]
    public int ManualMaxReportsPerSync { get; set; } = DefaultMaxReportsPerSync;

    [Range(0, int.MaxValue, ErrorMessage = "SettingsMaxReportsPerSyncInvalid")]
    public int AutomaticMaxReportsPerSync { get; set; } = DefaultMaxReportsPerSync;
}

public sealed class DiagnosticsSettings {
    public const int MaximumHeartbeatSeconds = 3600;
    public const int MaximumRetentionDays = 3650;
    public const int MaximumThresholdMs = 3600000;

    [Range(1, MaximumHeartbeatSeconds, ErrorMessage = "DebugHeartbeatInvalid")]
    public int HeartbeatSeconds { get; set; } = 1;

    [Range(1, MaximumRetentionDays, ErrorMessage = "DebugRetentionInvalid")]
    public int RetentionDays { get; set; } = 30;

    [Range(1, MaximumThresholdMs, ErrorMessage = "DebugThresholdInvalid")]
    public int RequestMs { get; set; } = 2000;

    [Range(1, MaximumThresholdMs, ErrorMessage = "DebugThresholdInvalid")]
    public int AnalysisMs { get; set; } = 2000;

    [Range(1, MaximumThresholdMs, ErrorMessage = "DebugThresholdInvalid")]
    public int PdfGenerationMs { get; set; } = 3000;

    [Range(1, MaximumThresholdMs, ErrorMessage = "DebugThresholdInvalid")]
    public int CarbonXMs { get; set; } = 6000;

    [Range(1, MaximumThresholdMs, ErrorMessage = "DebugThresholdInvalid")]
    public int SynchronizationMs { get; set; } = 10000;
}

public sealed record RuntimeSettings(WorkerSettings Worker, DiagnosticsSettings Diagnostics) {
    public bool HasCarbonXCredentials { get; init; }
}
