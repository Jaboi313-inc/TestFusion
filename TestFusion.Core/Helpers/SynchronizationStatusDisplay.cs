using Microsoft.Extensions.Localization;
using TestFusion.Core.Interfaces;
using TestFusion.Core.Models;

namespace TestFusion.Core.Helpers;

public static class SynchronizationStatusDisplay {
    public static string Format(SynchronizationStatus status, IStringLocalizer<SharedResource> localizer, ITimeZoneService timeZoneService) {
        string FormatTime(DateTimeOffset? time) => time is { } value ? timeZoneService.FormatForUser(value) : "-";
        return $"{localizer["SynchronizationWorkerStatus"]}: {localizer["SynchronizationWorker" + status.Worker]}  |  {localizer["SynchronizationLastSuccessful"]}: {FormatTime(status.LastSuccessfulSyncUtc)}  |  {localizer["SynchronizationNextAutomatic"]}: {FormatTime(status.NextAutomaticSyncUtc)}";
    }
}
