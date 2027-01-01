using System.Net;
using System.Text.Json;
using NodaTime;
using NodaTime.Text;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

/// <summary>
/// The app's side of a provider: the API does the work, whichever provider it is. The app never asks
/// Fazilet, Semerkand, Muwaqqit or Waqti itself and does not run the Acaroğlu calculation either.
/// </summary>
internal sealed class BackendDynamicPrayerTimeProvider(
        EDynamicPrayerTimeProviderType providerType,
        IBackendApiClient backendApiClient,
        BackendCacheRepository cache
    ) : IDynamicPrayerTimeProvider
{
    private static readonly RefitJsonContext s_json = RefitJsonContext.Default;

    public async Task<List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>> GetPrayerTimesAsync(
        ZonedDateTime date,
        BaseLocationData locationData,
        List<GenericSettingConfiguration> configurations,
        CancellationToken cancellationToken)
    {
        var request = new BackendPrayerTimesRequestDTO(
            providerType.ToString(),
            LocalDatePattern.Iso.Format(date.Date),
            date.Zone.Id,
            locationData,
            [.. configurations.Select(WithoutDisplaySettings)]);

        BackendPrayerTimesDTO answer;
        try
        {
            answer = await cache.GetOrFetchAsync(
                JsonSerializer.Serialize(request, s_json.BackendPrayerTimesRequestDTO),
                s_json.BackendPrayerTimesDTO,
                () => backendApiClient.GetPrayerTimesAsync(request, cancellationToken),
                cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalServiceException exception) when (exception.HttpStatusCode == (int)HttpStatusCode.NotFound)
        {
            throw new PrayerTimesNotAvailableForDateException(date.Date, providerType.ToString());
        }

        return [.. answer.Times.Select(x => (
            Enum.Parse<ETimeType>(x.TimeType),
            OffsetDateTimePattern.ExtendedIso.Parse(x.Time).GetValueOrThrow().InZone(date.Zone)))];
    }

    /// <summary>
    /// The user's own minutes are added by <c>DynamicPrayerTimeProviderManager</c>. Without them (and
    /// whether the time is shown) changing them needs no new request.
    /// </summary>
    private static GenericSettingConfiguration WithoutDisplaySettings(GenericSettingConfiguration configuration)
    {
        GenericSettingConfiguration copy = JsonSerializer.Deserialize(
            JsonSerializer.Serialize(configuration, s_json.GenericSettingConfiguration),
            s_json.GenericSettingConfiguration)!;
        copy.MinuteAdjustment = 0;
        copy.IsTimeShown = true;
        return copy;
    }

    /// <summary>The API checks this itself and answers with what it does not offer.</summary>
    public HashSet<ETimeType> GetUnsupportedTimeTypes() => [];

    public async Task<BaseLocationData> GetLocationInfo(ProfilePlaceInfo place, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(place);

        BackendLocationDataDTO answer = await backendApiClient.GetLocationDataAsync(
            new BackendLocationDataRequestDTO(
                providerType.ToString(),
                new BackendPlaceDTO(
                    place.ExternalID,
                    place.Latitude,
                    place.Longitude,
                    place.InfoLanguageCode,
                    place.Country,
                    place.State,
                    place.City,
                    place.CityDistrict,
                    place.PostCode,
                    place.Street,
                    place.TimezoneInfo.Name)),
            cancellationToken).ConfigureAwait(false);

        return answer.LocationData!;
    }
}

internal sealed class BackendDynamicPrayerTimeProviderFactory(
        IBackendApiClient backendApiClient,
        BackendCacheRepository cache
    ) : IDynamicPrayerTimeProviderFactory
{
    public IDynamicPrayerTimeProvider GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(EDynamicPrayerTimeProviderType source)
    {
        return new BackendDynamicPrayerTimeProvider(source, backendApiClient, cache);
    }
}
