using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Text;
using NodaTime.TimeZones;
using PrayerTimeEngine.Api.Contracts;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;

namespace PrayerTimeEngine.Api.Endpoints;

/// <summary>
/// The prayer times of the engine: a dynamic provider for a place and day, and the times of a mosque.
/// Stateless: no profiles, the caller sends place and settings. The providers cache their location data
/// and times in the server's database like in the app.
/// </summary>
public static class PrayerTimeEndpoints
{
    private static readonly LocalDatePattern s_datePattern = LocalDatePattern.Iso;
    /// <summary>ISO 8601 with the full offset, e.g. "2026-12-20T07:52:00+01:00".</summary>
    private static readonly OffsetDateTimePattern s_timePattern = OffsetDateTimePattern.CreateWithInvariantCulture("uuuu'-'MM'-'dd'T'HH':'mm':'sso<+HH:mm>");
    private static readonly LocalTimePattern s_localTimePattern = LocalTimePattern.CreateWithInvariantCulture("HH:mm");

    public static void MapPrayerTimeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/prayer-times/dynamic", GetDynamicPrayerTimesAsync);
        app.MapGet("/v1/prayer-times/mosque/{provider}/{externalId}", GetMosquePrayerTimesAsync);
    }

    internal static async Task<IResult> GetDynamicPrayerTimesAsync(
        DynamicPrayerTimesRequest request,
        IDynamicPrayerTimeProviderFactory providerFactory,
        IOptions<ApiOptions> options,
        CancellationToken cancellationToken)
    {
        if (request.Provider == EDynamicPrayerTimeProviderType.None || !Enum.IsDefined(request.Provider))
        {
            throw new BadRequestException("Field 'provider' is invalid");
        }

        if (request.Provider == EDynamicPrayerTimeProviderType.Acaroglu && !options.Value.EnableAcaroglu)
        {
            return ErrorResponses.Create(StatusCodes.Status403Forbidden, "The Acaroglu provider is not offered by this server");
        }

        LocalDate date = ParseDate(request.Date);
        DateTimeZone zone = DateTimeZoneProviders.Tzdb.GetZoneOrNull(request.Place?.Timezone ?? string.Empty)
            ?? throw new BadRequestException("Field 'place.timezone' is not a known IANA time zone");

        List<GenericSettingConfiguration> configurations = request.Configurations ?? [];
        if (configurations.Count == 0)
        {
            throw new BadRequestException("Field 'configurations' needs at least one time");
        }
        if (configurations.Any(x => x.Source != request.Provider))
        {
            throw new BadRequestException("Every configuration must name the provider as its 'source'");
        }

        IDynamicPrayerTimeProvider provider = providerFactory.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(request.Provider);
        List<ETimeType> unsupported = [.. configurations.Select(x => x.TimeType).Where(provider.GetUnsupportedTimeTypes().Contains)];
        if (unsupported.Count > 0)
        {
            throw new BadRequestException($"{request.Provider} does not offer: {string.Join(", ", unsupported)}");
        }

        ProfilePlaceInfo place = ToProfilePlace(request.Place!, zone, date);
        BaseLocationData? locationData = await provider.GetLocationInfo(place, cancellationToken).ConfigureAwait(false);
        if (locationData is null)
        {
            return ErrorResponses.Create(StatusCodes.Status404NotFound, $"{request.Provider} knows no location for this place");
        }

        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times = await provider
            .GetPrayerTimesAsync(date.AtStartOfDayInZone(zone), locationData, configurations, cancellationToken)
            .ConfigureAwait(false);

        // the minute adjustment of each setting, as in DynamicPrayerTimeProviderManager
        List<PrayerTimeOutput> output = [.. times
            .Select(x => (x.TimeType, Time: x.ZonedDateTime.PlusMinutes(configurations.First(c => c.TimeType == x.TimeType).MinuteAdjustment)))
            .OrderBy(x => x.TimeType)
            .Select(x => new PrayerTimeOutput(x.TimeType.ToString(), s_timePattern.Format(x.Time.ToOffsetDateTime())))];

        return Results.Ok(new DynamicPrayerTimesResponse(request.Provider, s_datePattern.Format(date), zone.Id, output));
    }

    internal static async Task<IResult> GetMosquePrayerTimesAsync(
        EMosquePrayerTimeProviderType provider,
        string externalId,
        string? date,
        IMosquePrayerTimeProviderFactory providerFactory,
        CancellationToken cancellationToken)
    {
        if (provider == EMosquePrayerTimeProviderType.None || !Enum.IsDefined(provider))
        {
            throw new BadRequestException("Path segment 'provider' is invalid");
        }

        LocalDate localDate = ParseDate(date);
        IMosquePrayerTimeProvider mosqueProvider = providerFactory.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(provider);
        IMosqueDailyPrayerTimes times;
        try
        {
            times = await mosqueProvider.GetPrayerTimesAsync(localDate, externalId, cancellationToken).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // the mosque providers report an unknown mosque or a page without times this way
            return ErrorResponses.Create(StatusCodes.Status404NotFound, $"{provider} has no prayer times for '{externalId}'");
        }

        return Results.Ok(new MosquePrayerTimesResponse(
            provider,
            times.ExternalID,
            s_datePattern.Format(times.Date),
            Format(times.Fajr),
            Format(times.Shuruq),
            Format(times.Dhuhr),
            Format(times.Asr),
            Format(times.Maghrib),
            Format(times.Isha),
            Format(times.Jumuah),
            Format(times.Jumuah2),
            Format(times.FajrCongregation),
            Format(times.DhuhrCongregation),
            Format(times.AsrCongregation),
            Format(times.MaghribCongregation),
            Format(times.IshaCongregation)));
    }

    private static string? Format(LocalTime? time) => time is LocalTime value ? s_localTimePattern.Format(value) : null;

    private static LocalDate ParseDate(string? date)
    {
        ParseResult<LocalDate> result = s_datePattern.Parse(date ?? string.Empty);
        return result.Success
            ? result.Value
            : throw new BadRequestException("Date is missing or not in the form yyyy-MM-dd");
    }

    private static ProfilePlaceInfo ToProfilePlace(PlaceInput input, DateTimeZone zone, LocalDate date)
    {
        ZoneInterval interval = zone.GetZoneInterval(date.AtStartOfDayInZone(zone).ToInstant());

        return new ProfilePlaceInfo
        {
            ExternalID = input.ExternalId,
            Latitude = input.Latitude,
            Longitude = input.Longitude,
            InfoLanguageCode = input.LanguageCode,
            Country = input.Country!,
            State = input.State,
            City = input.City!,
            CityDistrict = input.CityDistrict ?? string.Empty,
            PostCode = input.PostCode ?? string.Empty,
            Street = input.Street ?? string.Empty,
            TimezoneInfo = new TimezoneInfo
            {
                Name = zone.Id,
                DisplayName = interval.Name,
                UtcOffsetSeconds = interval.WallOffset.Seconds
            }
        };
    }
}
