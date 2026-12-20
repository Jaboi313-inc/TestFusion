using System.Text.Json;
using System.Text.Json.Nodes;

namespace TestFusion.Core.Helpers;

public static class JsonHelper {
    public static string FormatJson(string json) {
        if (string.IsNullOrWhiteSpace(json)) {
            return string.Empty;
        }

        try {
            using var document = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(document.RootElement, new JsonSerializerOptions { WriteIndented = true });
        }
        catch (JsonException) {
            return json;
        }
    }

    public static bool JsonEquals(string firstJson, string secondJson) {
        try {
            var first = JsonNode.Parse(firstJson);
            var second = JsonNode.Parse(secondJson);

            return JsonNode.DeepEquals(first, second);
        }
        catch (JsonException) {
            return string.Equals(firstJson.Trim(), secondJson.Trim(), StringComparison.Ordinal);
        }
    }
    public static byte[] SerializeIndented<T>(T data) {
        return JsonSerializer.SerializeToUtf8Bytes(data, new JsonSerializerOptions { WriteIndented = true });
    }
}
