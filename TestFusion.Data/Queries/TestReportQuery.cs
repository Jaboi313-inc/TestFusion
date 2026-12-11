using Microsoft.EntityFrameworkCore;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Data.Queries;

public static class TestReportQuery {
    public static IQueryable<TestReportModel> ApplyFilters(this IQueryable<TestReportModel> query, TestReportFilter filter, ITimeZoneService timeZoneService) {

        if (!string.IsNullOrWhiteSpace(filter.PartNumber)) {
            var value = filter.PartNumber.Trim();
            query = query.Where(x => EF.Functions.ILike(x.PartNumber, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.Brand)) {
            var value = filter.Brand.Trim();
            query = query.Where(x => EF.Functions.ILike(x.PartBrand, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.Type)) {
            var value = filter.Type.Trim();
            query = query.Where(x => EF.Functions.ILike(x.PartType, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.InjectorSerialNumber)) {
            var value = filter.InjectorSerialNumber.Trim();
            query = query.Where(x => EF.Functions.ILike(x.InjectorSerialNumber, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.CustomerName)) {
            var value = filter.CustomerName.Trim();
            query = query.Where(x => EF.Functions.ILike(x.CustomerName, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.CustomerPhone)) {
            var value = filter.CustomerPhone.Trim();
            query = query.Where(x => EF.Functions.ILike(x.CustomerPhone, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.CustomerMail)) {
            var value = filter.CustomerMail.Trim();
            query = query.Where(x => EF.Functions.ILike(x.CustomerMail, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.CustomerNotes)) {
            var value = filter.CustomerNotes.Trim();
            query = query.Where(x => EF.Functions.ILike(x.CustomerNotes, $"%{value}%"));
        }

        if (!string.IsNullOrWhiteSpace(filter.TestNotes)) {
            var value = filter.TestNotes.Trim();
            query = query.Where(x => EF.Functions.ILike(x.TestNotes, $"%{value}%"));
        }

        if (filter.DateFrom.HasValue) {
            var fromUtc = timeZoneService.ConvertUserToUtc(filter.DateFrom.Value.Date);
            query = query.Where(x => x.TimeOffTesting >= fromUtc);
        }

        if (filter.DateTo.HasValue) {
            var toUtcExclusive = timeZoneService.ConvertUserToUtc(filter.DateTo.Value.Date.AddDays(1));
            query = query.Where(x => x.TimeOffTesting < toUtcExclusive);
        }

        return query;
    }
}
