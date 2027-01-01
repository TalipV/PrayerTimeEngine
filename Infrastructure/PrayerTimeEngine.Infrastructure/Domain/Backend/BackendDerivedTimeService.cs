using System.Text.Json;
using NodaTime;
using NodaTime.Text;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

/// <summary>The app's side of the derived times: the API calculates them.</summary>
internal sealed class BackendDerivedTimeService(IBackendApiClient backendApiClient, BackendCacheRepository cache) : IDerivedTimeService
{
    public async Task<List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>> GetDerivedTimesAsync(
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times,
        List<GenericSettingConfiguration> configurations,
        CancellationToken cancellationToken)
    {
        DateTimeZone zone = times[0].ZonedDateTime.Zone;
        var request = new BackendDerivedTimesRequestDTO(
            zone.Id,
            [.. times.OrderBy(x => x.TimeType).Select(x => new BackendPrayerTimeDTO(x.TimeType.ToString(), OffsetDateTimePattern.ExtendedIso.Format(x.ZonedDateTime.ToOffsetDateTime())))],
            configurations);

        BackendPrayerTimesDTO answer = await cache.GetOrFetchAsync(
            "derived" + JsonSerializer.Serialize(request, RefitJsonContext.Default.BackendDerivedTimesRequestDTO),
            RefitJsonContext.Default.BackendPrayerTimesDTO,
            () => backendApiClient.GetDerivedTimesAsync(request, cancellationToken),
            cancellationToken).ConfigureAwait(false);

        return answer.ToTimes(zone);
    }
}
