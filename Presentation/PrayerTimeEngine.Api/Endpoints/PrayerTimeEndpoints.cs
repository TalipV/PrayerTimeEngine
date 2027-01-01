using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using NodaTime;
using NodaTime.Text;
using NodaTime.TimeZones;
using PrayerTimeEngine.Api.Contracts;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.Models;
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
public static partial class PrayerTimeEndpoints
{
    private static readonly LocalDatePattern s_datePattern = LocalDatePattern.Iso;
    /// <summary>ISO 8601 with the full offset, e.g. "2026-12-20T07:52:00+01:00".</summary>
    private static readonly OffsetDateTimePattern s_timePattern = OffsetDateTimePattern.CreateWithInvariantCulture("uuuu'-'MM'-'dd'T'HH':'mm':'sso<+HH:mm>");
    private static readonly LocalTimePattern s_localTimePattern = LocalTimePattern.CreateWithInvariantCulture("HH:mm");

    public static void MapPrayerTimeEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapPost("/v1/location-data", GetLocationDataAsync);
        app.MapGet("/v1/mosques/{provider}", GetMosqueAsync);
        app.MapPost("/v1/prayer-times/derived", GetDerivedPrayerTimesAsync);
        app.MapPost("/v1/prayer-times/dynamic", GetDynamicPrayerTimesAsync);
        app.MapPost("/v1/prayer-times/profile", GetProfilePrayerTimesAsync);
        app.MapGet("/v1/prayer-times/mosque/{provider}/{externalId}", GetMosquePrayerTimesAsync);
    }

    internal static async Task<IResult> GetLocationDataAsync(
        LocationDataRequest request,
        IDynamicPrayerTimeProviderFactory providerFactory,
        IOptions<ApiOptions> options,
        ISystemInfoService systemInfoService,
        CancellationToken cancellationToken)
    {
        if (CheckProvider(request.Provider, options.Value) is IResult refusal)
        {
            return refusal;
        }

        DateTimeZone zone = ReadTimeZone(request.Place?.Timezone, "place.timezone");
        ProfilePlaceInfo place = ToProfilePlace(request.Place!, zone, systemInfoService.GetCurrentInstant().InZone(zone).Date);
        BaseLocationData? locationData = await providerFactory
            .GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(request.Provider)
            .GetLocationInfo(place, cancellationToken)
            .ConfigureAwait(false);

        return Results.Ok(new LocationDataResponse(locationData));
    }

    internal static async Task<IResult> GetDerivedPrayerTimesAsync(
        DerivedPrayerTimesRequest request,
        IDerivedTimeService derivedTimeService,
        CancellationToken cancellationToken)
    {
        DateTimeZone zone = ReadTimeZone(request.Timezone, "timezone");
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times = [];
        foreach (PrayerTimeOutput time in request.Times ?? [])
        {
            ParseResult<OffsetDateTime> parsed = OffsetDateTimePattern.ExtendedIso.Parse(time.Time ?? string.Empty);
            if (!parsed.Success || !Enum.TryParse(time.TimeType, out ETimeType timeType) || !Enum.IsDefined(timeType))
            {
                throw new BadRequestException("Field 'times' contains an invalid time");
            }

            times.Add((timeType, parsed.Value.InZone(zone)));
        }

        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> derivedTimes =
            await derivedTimeService.GetDerivedTimesAsync(times, request.Configurations ?? [], cancellationToken).ConfigureAwait(false);

        return Results.Ok(new DerivedPrayerTimesResponse(
            [.. derivedTimes.Select(x => new PrayerTimeOutput(x.TimeType.ToString(), s_timePattern.Format(x.ZonedDateTime.ToOffsetDateTime())))]));
    }

    internal static async Task<IResult> GetMosqueAsync(
        EMosquePrayerTimeProviderType provider,
        string? id,
        IMosquePrayerTimeProviderFactory providerFactory,
        CancellationToken cancellationToken)
    {
        CheckMosque(provider, id);
        MosqueIdentity? mosque = await providerFactory
            .GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(provider)
            .GetMosqueIdentityAsync(id!, cancellationToken)
            .ConfigureAwait(false);

        return mosque is null
            ? ErrorResponses.Create(StatusCodes.Status404NotFound, $"{provider} knows no mosque '{id}'")
            : Results.Ok(new MosqueResponse(mosque.ExternalID, mosque.Name));
    }

    private static IResult? CheckProvider(EDynamicPrayerTimeProviderType provider, ApiOptions options)
    {
        if (provider == EDynamicPrayerTimeProviderType.None || !Enum.IsDefined(provider))
        {
            throw new BadRequestException("Field 'provider' is invalid");
        }

        return provider == EDynamicPrayerTimeProviderType.Acaroglu && !options.EnableAcaroglu
            ? ErrorResponses.Create(StatusCodes.Status403Forbidden, "The Acaroglu provider is not offered by this server")
            : null;
    }

    private static DateTimeZone ReadTimeZone(string? timezone, string field)
    {
        return DateTimeZoneProviders.Tzdb.GetZoneOrNull(timezone ?? string.Empty)
            ?? throw new BadRequestException($"Field '{field}' is not a known IANA time zone");
    }

    /// <summary>The identifier becomes part of an address at the mosque app, so nothing else is let through.</summary>
    private static void CheckMosque(EMosquePrayerTimeProviderType provider, string? externalID)
    {
        if (provider == EMosquePrayerTimeProviderType.None || !Enum.IsDefined(provider))
        {
            throw new BadRequestException("Path segment 'provider' is invalid");
        }

        if (!MosqueIDRegex().IsMatch(externalID ?? string.Empty))
        {
            throw new BadRequestException("The identifier of the mosque is missing or invalid");
        }
    }

    /// <summary>A slug or number, or Mawaqit's "id/11504".</summary>
    [GeneratedRegex(@"^[\w.-]{1,200}(/\d{1,20})?\z")]
    private static partial Regex MosqueIDRegex();

    internal static async Task<IResult> GetDynamicPrayerTimesAsync(
        DynamicPrayerTimesRequest request,
        IDynamicPrayerTimeProviderFactory providerFactory,
        IOptions<ApiOptions> options,
        CancellationToken cancellationToken)
    {
        if (CheckProvider(request.Provider, options.Value) is IResult refusal)
        {
            return refusal;
        }

        LocalDate date = ParseDate(request.Date);
        DateTimeZone zone = request.LocationData is null
            ? ReadTimeZone(request.Place?.Timezone, "place.timezone")
            : ReadTimeZone(request.Timezone, "timezone");
        if (request.LocationData is not null && request.LocationData.Source != request.Provider)
        {
            throw new BadRequestException("Field 'locationData' belongs to another provider");
        }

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
        CheckTimeTypes(provider, request.Provider, configurations);

        BaseLocationData? locationData = request.LocationData
            ?? await provider.GetLocationInfo(ToProfilePlace(request.Place!, zone, date), cancellationToken).ConfigureAwait(false);
        if (locationData is null)
        {
            return ErrorResponses.Create(StatusCodes.Status404NotFound, $"{request.Provider} knows no location for this place");
        }

        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times =
            await GetAdjustedTimesAsync(provider, date.AtStartOfDayInZone(zone), locationData, configurations, cancellationToken).ConfigureAwait(false);

        List<PrayerTimeOutput> output = [.. times
            .OrderBy(x => x.TimeType)
            .Select(x => new PrayerTimeOutput(x.TimeType.ToString(), s_timePattern.Format(x.ZonedDateTime.ToOffsetDateTime())))];

        return Results.Ok(new DynamicPrayerTimesResponse(request.Provider, s_datePattern.Format(date), zone.Id, output));
    }

    private static void CheckTimeTypes(IDynamicPrayerTimeProvider provider, EDynamicPrayerTimeProviderType providerType, List<GenericSettingConfiguration> configurations)
    {
        List<ETimeType> unsupported = [.. configurations.Select(x => x.TimeType).Where(provider.GetUnsupportedTimeTypes().Contains)];
        if (unsupported.Count > 0)
        {
            throw new BadRequestException($"{providerType} does not offer: {string.Join(", ", unsupported)}");
        }
    }

    /// <summary>The provider's times with the minute adjustment of each setting, as in DynamicPrayerTimeProviderManager.</summary>
    private static async Task<List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>> GetAdjustedTimesAsync(
        IDynamicPrayerTimeProvider provider,
        ZonedDateTime date,
        BaseLocationData locationData,
        List<GenericSettingConfiguration> configurations,
        CancellationToken cancellationToken)
    {
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times =
            await provider.GetPrayerTimesAsync(date, locationData, configurations, cancellationToken).ConfigureAwait(false);

        return [.. times.Select(x => (x.TimeType, x.ZonedDateTime.PlusMinutes(configurations.First(c => c.TimeType == x.TimeType).MinuteAdjustment)))];
    }

    internal static async Task<IResult> GetProfilePrayerTimesAsync(
        ProfilePrayerTimesRequest request,
        IDynamicPrayerTimeProviderFactory providerFactory,
        IDerivedTimeService derivedTimeService,
        ISystemInfoService systemInfoService,
        IOptions<ApiOptions> options,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        DateTimeZone zone = ReadTimeZone(request.Timezone, "timezone");
        LocalDate date = request.Date is null ? systemInfoService.GetCurrentInstant().InZone(zone).Date : ParseDate(request.Date);
        List<GenericSettingConfiguration> configurations = request.Configurations ?? [];
        ILookup<bool, GenericSettingConfiguration> configurationsByIsDerived = configurations.ToLookup(x => x.Source == EDynamicPrayerTimeProviderType.None);
        List<IGrouping<EDynamicPrayerTimeProviderType, GenericSettingConfiguration>> providers = [.. configurationsByIsDerived[false].GroupBy(x => x.Source)];
        if (providers.Count == 0)
        {
            throw new BadRequestException("Field 'configurations' needs at least one time of a provider");
        }

        foreach (IGrouping<EDynamicPrayerTimeProviderType, GenericSettingConfiguration> provider in providers)
        {
            if (CheckProvider(provider.Key, options.Value) is IResult refusal)
            {
                return refusal;
            }
        }

        // a provider that fails costs only its own times, as in the app
        List<Exception> failures = [];
        List<string> errors = [];
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>[] timesByProvider = await Task.WhenAll(providers.Select(async group =>
        {
            try
            {
                BaseLocationData locationData = request.LocationData?.Find(x => x.Source == group.Key)
                    ?? throw new BadRequestException($"Field 'locationData' has nothing for {group.Key}");
                IDynamicPrayerTimeProvider provider = providerFactory.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(group.Key);
                CheckTimeTypes(provider, group.Key, [.. group]);
                return await GetAdjustedTimesAsync(provider, date.AtStartOfDayInZone(zone), locationData, [.. group], cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
            {
                lock (failures)
                {
                    failures.Add(exception);
                    errors.Add(exception switch
                    {
                        BadRequestException or PrayerTimesNotAvailableForDateException => exception.Message,
                        _ when ExternalServiceException.FindIn(exception) is ExternalServiceException external => $"{external.ServiceName}: {external.Failure}",
                        _ => $"{group.Key}: internal error",
                    });
                }

                return [];
            }
        })).ConfigureAwait(false);

        if (failures.Count == providers.Count)
        {
            // nothing to show: answered (and logged) like the failure of a single provider
            ExceptionDispatchInfo.Throw(failures[0]);
        }

        foreach (Exception failure in failures)
        {
            loggerFactory.CreateLogger(typeof(PrayerTimeEndpoints)).LogWarning(failure, "A provider failed for a profile");
        }

        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times = [.. timesByProvider.SelectMany(x => x)];
        times.AddRange(await derivedTimeService.GetDerivedTimesAsync(times, [.. configurationsByIsDerived[true]], cancellationToken).ConfigureAwait(false));

        Dictionary<string, string> output = [];
        foreach ((ETimeType timeType, ZonedDateTime time) in times.OrderBy(x => x.TimeType))
        {
            output[timeType.ToString()] = s_timePattern.Format(time.ToOffsetDateTime());
        }

        return Results.Ok(new ProfilePrayerTimesResponse(s_datePattern.Format(date), zone.Id, output, errors));
    }

    internal static async Task<IResult> GetMosquePrayerTimesAsync(
        EMosquePrayerTimeProviderType provider,
        string externalId,
        string? date,
        IMosquePrayerTimeProviderFactory providerFactory,
        CancellationToken cancellationToken)
    {
        CheckMosque(provider, externalId);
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
