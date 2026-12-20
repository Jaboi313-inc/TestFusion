using Microsoft.Extensions.Localization;

namespace TestFusion.Core.Helpers;

public static class TimeWindowDisplayHelper {
    public static string FormatTimeWindow(int minutes, IStringLocalizer<SharedResource> localizer) {
        const int minutesPerHour = 60;
        const int minutesPerDay = 60 * 24;
        const int minutesPerWeek = 60 * 24 * 7;
        const int minutesPerMonth = 60 * 24 * 30;
        const int minutesPerYear = 60 * 24 * 365;

        if (minutes >= minutesPerYear &&
            minutes % minutesPerYear == 0)
        {
            var value = minutes / minutesPerYear;

            return FormatTimeValue(localizer,
                value,
                "TimeYear",
                "TimeYears"
            );
        }

        if (minutes >= minutesPerMonth &&
            minutes % minutesPerMonth == 0)
        {
            var value = minutes / minutesPerMonth;

            return FormatTimeValue(localizer,
                value,
                "TimeMonth",
                "TimeMonths"
            );
        }

        if (minutes >= minutesPerWeek &&
            minutes % minutesPerWeek == 0)
        {
            var value = minutes / minutesPerWeek;

            return FormatTimeValue(localizer,
                value,
                "TimeWeek",
                "TimeWeeks"
            );
        }

        if (minutes >= minutesPerDay &&
            minutes % minutesPerDay == 0)
        {
            var value = minutes / minutesPerDay;

            return FormatTimeValue(localizer,
                value,
                "TimeDay",
                "TimeDays"
            );
        }

        if (minutes >= minutesPerHour &&
            minutes % minutesPerHour == 0)
        {
            var value = minutes / minutesPerHour;

            return FormatTimeValue(localizer,
                value,
                "TimeHour",
                "TimeHours"
            );
        }

        return FormatTimeValue(localizer,
            minutes,
            "TimeMinute",
            "TimeMinutes"
        );
    }

    private static string FormatTimeValue(IStringLocalizer<SharedResource> localizer,
        int value,
        string singularResourceKey,
        string pluralResourceKey)
    {
        var unit =
            value == 1
                ? localizer[singularResourceKey].Value
                : localizer[pluralResourceKey].Value;

        return $"{value} {unit}";
    }
}
