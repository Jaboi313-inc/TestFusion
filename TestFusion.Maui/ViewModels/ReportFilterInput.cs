using Microsoft.Extensions.Localization;
using TestFusion.Core;
using TestFusion.Core.Models;

namespace TestFusion.Maui.ViewModels;

public sealed class ReportFilterInput(IStringLocalizer<SharedResource> localizer, Action changed) {
    public FilterField PartNumber { get; } = new(localizer["InjectorPartNumber"], changed);
    public FilterField Brand { get; } = new(localizer["InjectorBrand"], changed);
    public FilterField Type { get; } = new(localizer["InjectorType"], changed);
    public FilterField CustomerName { get; } = new(localizer["CustomerName"], changed);
    public FilterField CustomerPhone { get; } = new(localizer["CustomerPhoneNumber"], changed);
    public FilterField CustomerMail { get; } = new(localizer["CustomerMail"], changed);
    public FilterField CustomerNotes { get; } = new(localizer["CustomerNote"], changed);
    public FilterField InjectorSerialNumber { get; } = new(localizer["InjectorSerialNumber"], changed);
    public FilterField TestNotes { get; } = new(localizer["TestNote"], changed);
    public string DateFromLabel { get; } = localizer["FilterDateFrom"];
    public string DateToLabel { get; } = localizer["FilterDateTo"];
    private DateTime? _dateFrom;
    private DateTime? _dateTo;

    public DateTime? DateFrom {
        get => _dateFrom;
        set {
            if (_dateFrom == value) { return; }
            _dateFrom = value;
            changed();
        }
    }

    public DateTime? DateTo {
        get => _dateTo;
        set {
            if (_dateTo == value) { return; }
            _dateTo = value;
            changed();
        }
    }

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

public sealed class FilterField(string label, Action changed) {
    private string? _value;
    public string Label { get; } = label;

    public string? Value {
        get => _value;
        set {
            if (_value == value) { return; }
            _value = value;
            changed();
        }
    }
}
