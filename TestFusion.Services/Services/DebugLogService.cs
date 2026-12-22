using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TestFusion.Core.Models;

namespace TestFusion.Services.Services;

public static class DebugLogService {
    public static List<DebugLogEntry> LoadLogs(string logDirectory, int maxEntries, Action<Exception, string>? onReadError = null) {
        if (!Directory.Exists(logDirectory)) {
            return [];
        }

        var files = Directory
            .EnumerateFiles(logDirectory, "*.jsonl")
            .Where(path => {
                var name = Path.GetFileName(path);
                return name.StartsWith("web-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("worker-", StringComparison.OrdinalIgnoreCase) || name.StartsWith("maui-", StringComparison.OrdinalIgnoreCase);
            })
            .OrderByDescending(System.IO.File.GetLastWriteTimeUtc)
            .ToList();

        var entries = new List<DebugLogEntry>();

        foreach (var file in files) {
            entries.AddRange(ReadLogFile(file, maxEntries, onReadError));
        }

        return entries
            .OrderByDescending(x => x.Timestamp)
            .Take(maxEntries)
            .ToList();
    }

    private static IEnumerable<DebugLogEntry> ReadLogFile(string filePath, int maxEntries, Action<Exception, string>? onReadError) {
        var lines = new Queue<string>();

        try {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(stream);

            while (reader.ReadLine() is { } line) {
                lines.Enqueue(line);

                if (lines.Count > maxEntries) {
                    lines.Dequeue();
                }
            }
        }
        catch (Exception ex) {
            onReadError?.Invoke(ex, filePath);
            yield break;
        }

        foreach (var line in lines) {
            var entry = ParseLogLine(line, filePath);

            if (entry != null) {
                yield return entry;
            }
        }
    }

    public static DebugLogEntry? ParseLogLine(string line, string filePath) {
        try {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;

            if (!root.TryGetProperty("@t", out var timestampElement) ||
                !DateTimeOffset.TryParse(timestampElement.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp)) {
                return null;
            }

            var level = root.TryGetProperty("@l", out var levelElement)
                ? levelElement.GetString() ?? "Information"
                : "Information";

            var fullSourceContext = root.TryGetProperty("SourceContext", out var sourceElement)
                ? GetJsonValue(sourceElement)
                : string.Empty;

            var sourceContext = fullSourceContext;

            if (sourceContext.Contains('.')) {
                sourceContext = sourceContext[(sourceContext.LastIndexOf('.') + 1)..];
            }

            var properties = new Dictionary<string, string>();

            foreach (var property in root.EnumerateObject()) {
                if (property.Name.StartsWith('@') || property.Name == "SourceContext") {
                    continue;
                }

                properties[property.Name] = GetJsonValue(property.Value);
            }

            var message = root.TryGetProperty("@m", out var renderedMessageElement)
                ? renderedMessageElement.GetString() ?? string.Empty
                : root.TryGetProperty("@mt", out var templateElement)
                    ? RenderMessage(templateElement.GetString() ?? string.Empty, properties)
                    : string.Empty;

            long? durationMs = null;

            if (properties.TryGetValue("DurationMs", out var durationValue) && long.TryParse(durationValue, out var parsedDuration)) {
                durationMs = parsedDuration;
            }
            else if (properties.TryGetValue("ElapsedMilliseconds", out var elapsedValue) && long.TryParse(elapsedValue, out var parsedElapsed)) {
                durationMs = parsedElapsed;
            }

            properties.Remove("DurationMs");
            properties.Remove("ElapsedMilliseconds");

            var exception = root.TryGetProperty("@x", out var exceptionElement)
                ? exceptionElement.GetString()
                : null;

            var fileName = Path.GetFileName(filePath);
            var application = fileName.StartsWith("worker-", StringComparison.OrdinalIgnoreCase) ? "Worker" : fileName.StartsWith("maui-", StringComparison.OrdinalIgnoreCase) ? "MAUI" : "Web";

            return new DebugLogEntry {
                Timestamp = timestamp,
                Application = application,
                Category = GetLogCategory(fullSourceContext),
                Level = level,
                SourceContext = sourceContext,
                Message = message,
                DurationMs = durationMs,
                Exception = exception,
                Properties = properties
            };
        }
        catch (JsonException) {
            return null;
        }
    }

    private static string GetLogCategory(string sourceContext) {
        if ((sourceContext.Contains("AnalysisViewModel", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("AnalysisController", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("AnalysisWorkflowService", StringComparison.OrdinalIgnoreCase))) return "Analysis";
        if (sourceContext.Contains("Settings", StringComparison.OrdinalIgnoreCase)) return "Settings";
        if (sourceContext.Contains("SyncService", StringComparison.OrdinalIgnoreCase) || sourceContext.Equals("Worker", StringComparison.OrdinalIgnoreCase)) return "Synchronization";
        if (sourceContext.Contains("PlaywrightService", StringComparison.OrdinalIgnoreCase)) return "CarbonX";
        if (sourceContext.Contains("RequestLoggingMiddleware", StringComparison.OrdinalIgnoreCase)) return "Navigation";
        if ((sourceContext.Contains("DebugPage", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("DebugController", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("DebugOverviewService", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("ReportJsonService", StringComparison.OrdinalIgnoreCase))) return "Debug";
        if (sourceContext.Contains("LogRetention", StringComparison.OrdinalIgnoreCase)) return "Maintenance";
        if (sourceContext.Contains("EntityFramework", StringComparison.OrdinalIgnoreCase) || sourceContext.Contains("DbContext", StringComparison.OrdinalIgnoreCase)) return "Database";
        if (sourceContext.StartsWith("Microsoft", StringComparison.OrdinalIgnoreCase) || sourceContext.StartsWith("System", StringComparison.OrdinalIgnoreCase)) return "System";

        return "Application";
    }

    private static string RenderMessage(string template, IReadOnlyDictionary<string, string> properties) {
        return Regex.Replace(template, @"\{[@$]?([A-Za-z0-9_]+)(?:[^}]*)\}", match => {
            var key = match.Groups[1].Value;
            return properties.TryGetValue(key, out var value) ? value : match.Value;
        });
    }

    private static string GetJsonValue(JsonElement element) {
        return element.ValueKind switch {
            JsonValueKind.String => element.GetString() ?? string.Empty,
            JsonValueKind.Null => string.Empty,
            _ => element.GetRawText()
        };
    }

    public static List<DebugLogEntry> FilterLogs(IEnumerable<DebugLogEntry> logs, string? application, string? category, string? level, string? search) {
        var filtered = logs;

        if (!string.IsNullOrWhiteSpace(application)) filtered = filtered.Where(log => log.Application.Equals(application, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(category)) filtered = filtered.Where(log => log.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(level)) filtered = filtered.Where(log => log.Level.Equals(level, StringComparison.OrdinalIgnoreCase));

        if (!string.IsNullOrWhiteSpace(search)) {
            filtered = filtered.Where(log => {
                var searchable = string.Join(" ", new[] { log.Message, log.SourceContext, log.Application, log.Category, log.Level, log.Exception ?? string.Empty, log.DurationMs?.ToString() ?? string.Empty }.Concat(log.Properties.Select(property => $"{property.Key} {property.Value}")));
                return searchable.Contains(search, StringComparison.OrdinalIgnoreCase);
            });
        }

        return filtered.OrderByDescending(log => log.Timestamp).ToList();
    }

    public static string ExportJson(IEnumerable<DebugLogEntry> logs) {
        var json = JsonSerializer.Serialize(logs.Select(log => new {
            timestamp = log.Timestamp.ToLocalTime(),
            application = log.Application,
            category = log.Category,
            level = log.Level,
            message = log.Message,
            durationMs = log.DurationMs,
            source = log.SourceContext,
            exception = log.Exception,
            properties = log.Properties
        }), new JsonSerializerOptions { WriteIndented = true });
        return json;
    }

    public static string ExportText(IEnumerable<DebugLogEntry> logs) {
        var text = new StringBuilder();

        foreach (var log in logs) {
            text.Append(log.Timestamp.ToLocalTime().ToString("dd-MM-yyyy HH:mm:ss"));
            text.Append(" | ").Append(log.Application);
            text.Append(" | ").Append(log.Category);
            text.Append(" | ").Append(log.Level);
            text.Append(" | ").AppendLine(log.Message);

            if (log.DurationMs.HasValue) {
                text.AppendLine($"  Duration: {log.DurationMs.Value} ms");
            }

            text.AppendLine($"  Source: {log.SourceContext}");

            foreach (var property in log.Properties) {
                text.AppendLine($"  {property.Key}: {property.Value}");
            }

            if (!string.IsNullOrWhiteSpace(log.Exception)) {
                text.AppendLine($"  Exception: {log.Exception}");
            }

            text.AppendLine();
        }

        return text.ToString();
    }
}
