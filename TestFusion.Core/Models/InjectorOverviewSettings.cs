using System.Text.Json;
using TestFusion.Core.Enums;

namespace TestFusion.Core.Models;

public sealed class InjectorOverviewSettings {
    public InjectorActionMode ActionMode { get; set; } = InjectorActionMode.FloatingBottom;
    public bool ShowPartNumber { get; set; } = true;
    public bool ShowBrand { get; set; } = true;
    public bool ShowType { get; set; } = true;
    public bool ShowDateTime { get; set; } = true;
    public bool ShowSerialNumber { get; set; } = false;
    public bool ShowCustomerName { get; set; } = false;
    public bool ShowCustomerPhone { get; set; } = false;
    public bool ShowCustomerMail { get; set; } = false;
    public bool ShowCustomerNotes { get; set; } = false;
    public bool ShowTestNotes { get; set; } = false;

    public IReadOnlyList<InjectorOverviewColumn> GetVisibleColumns() {
        var columns = new List<InjectorOverviewColumn>();
        if (ShowPartNumber) { columns.Add(new("partnumber", "InjectorPartNumber")); }
        if (ShowBrand) { columns.Add(new("brand", "InjectorBrand")); }
        if (ShowType) { columns.Add(new("type", "InjectorType")); }
        if (ShowDateTime) { columns.Add(new("datetime", "InjectorDateTime")); }
        if (ShowSerialNumber) { columns.Add(new("serialnumber", "InjectorSerialNumber")); }
        if (ShowCustomerName) { columns.Add(new("customername", "CustomerName")); }
        if (ShowCustomerPhone) { columns.Add(new("customerphone", "CustomerPhoneNumber")); }
        if (ShowCustomerMail) { columns.Add(new("customermail", "CustomerMail")); }
        if (ShowCustomerNotes) { columns.Add(new("customernotes", "CustomerNote")); }
        if (ShowTestNotes) { columns.Add(new("testnotes", "TestNote")); }
        return columns;
    }

    public static InjectorOverviewSettings FromJson(string? json) {
        if (string.IsNullOrWhiteSpace(json)) { return new(); }
        try {
            var settings = JsonSerializer.Deserialize<InjectorOverviewSettings>(json);
            return settings != null && settings.IsValid() ? settings : new();
        } catch (JsonException) { return new(); }
    }

    public bool IsValid() => Enum.IsDefined(ActionMode) && GetVisibleColumns().Count > 0;
    public string ToJson() => JsonSerializer.Serialize(this);
}

public sealed record InjectorOverviewColumn(string Key, string LabelKey) {
    public string GetDisplayValue(TestReportModel item, Func<DateTimeOffset, string> formatDate) => Key switch {
        "partnumber" => item.PartNumber ?? string.Empty,
        "brand" => item.PartBrand ?? string.Empty,
        "type" => item.PartType ?? string.Empty,
        "datetime" => formatDate(item.TimeOffTesting),
        "serialnumber" => item.InjectorSerialNumber ?? string.Empty,
        "customername" => item.CustomerName ?? string.Empty,
        "customerphone" => item.CustomerPhone ?? string.Empty,
        "customermail" => item.CustomerMail ?? string.Empty,
        "customernotes" => item.CustomerNotes ?? string.Empty,
        "testnotes" => item.TestNotes ?? string.Empty,
        _ => string.Empty
    };
}
