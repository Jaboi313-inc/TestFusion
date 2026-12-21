using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Models;

namespace TestFusion.Maui.ViewModels;

public sealed class ReportFilterInput(IStringLocalizer<SharedResource> localizer) {
    public FilterField PartNumber { get; } = new(localizer["InjectorPartNumber"]);
    public FilterField Brand { get; } = new(localizer["InjectorBrand"]);
    public FilterField Type { get; } = new(localizer["InjectorType"]);
    public FilterField CustomerName { get; } = new(localizer["CustomerName"]);
    public FilterField CustomerPhone { get; } = new(localizer["CustomerPhoneNumber"]);
    public FilterField CustomerMail { get; } = new(localizer["CustomerMail"]);
    public FilterField CustomerNotes { get; } = new(localizer["CustomerNote"]);
    public FilterField InjectorSerialNumber { get; } = new(localizer["InjectorSerialNumber"]);
    public FilterField TestNotes { get; } = new(localizer["TestNote"]);
    public string DateFromLabel { get; } = localizer["FilterDateFrom"];
    public string DateToLabel { get; } = localizer["FilterDateTo"];
    public DateTime? DateFrom { get; set; }
    public DateTime? DateTo { get; set; }

    public TestReportFilter ToFilter() => new() {
        PartNumber = PartNumber.Value,
        Brand = Brand.Value,
        Type = Type.Value,
        CustomerName = CustomerName.Value,
        CustomerPhone = CustomerPhone.Value,
        CustomerMail = CustomerMail.Value,
        CustomerNotes = CustomerNotes.Value,
        InjectorSerialNumber = InjectorSerialNumber.Value,
        TestNotes = TestNotes.Value,
        DateFrom = DateFrom,
        DateTo = DateTo
    };
}

public sealed class FilterField(string label) {
    public string Label { get; } = label;
    public string? Value { get; set; }
}
