using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;

namespace PrayerTimeEngine.Api.Contracts;

/// <summary>
/// Times of one provider for one day and place. <see cref="Configurations"/> are the app's settings per
/// time (polymorphic, e.g. <c>{"$type":"MuwaqqitDegreeConfig", "timeType":"FajrGhalas", "source":"Muwaqqit", "degree":-8.5}</c>);
/// every configuration must name <see cref="Provider"/> as its source. The place is given either as
/// <see cref="Place"/>, or as <see cref="LocationData"/> (from <c>/v1/location-data</c>, saves the look up)
/// together with <see cref="Timezone"/>.
/// </summary>
public sealed record DynamicPrayerTimesRequest(
    EDynamicPrayerTimeProviderType Provider,
    string Date,
    PlaceInput? Place,
    List<GenericSettingConfiguration> Configurations,
    BaseLocationData? LocationData = null,
    string? Timezone = null);

/// <summary>
/// All times of a profile of the app in one request, for other programs such as Home Assistant. The app
/// creates this body, see <c>HomeAssistantExporter</c>.
/// </summary>
/// <param name="Timezone">IANA name.</param>
/// <param name="LocationData">What each used provider needs to know about the place (answer of <c>/v1/location-data</c>).</param>
/// <param name="Configurations">The settings of all times, of any provider; those of derived times have the source "None".</param>
/// <param name="Date">yyyy-MM-dd; today in the time zone if missing.</param>
public sealed record ProfilePrayerTimesRequest(
    string Timezone,
    List<BaseLocationData> LocationData,
    List<GenericSettingConfiguration> Configurations,
    string? Date = null);

/// <summary>
/// <paramref name="Times"/> by name of the time (e.g. "FajrStart"), with offset. Times of a provider that
/// failed are missing, <paramref name="Errors"/> says why.
/// </summary>
public sealed record ProfilePrayerTimesResponse(
    string Date,
    string Timezone,
    Dictionary<string, string> Times,
    List<string> Errors);

/// <summary>The known times of one day, from which the derived times (e.g. the middle of the night) follow.</summary>
public sealed record DerivedPrayerTimesRequest(
    string Timezone,
    List<PrayerTimeOutput> Times,
    List<GenericSettingConfiguration>? Configurations);

public sealed record DerivedPrayerTimesResponse(List<PrayerTimeOutput> Times);

/// <summary>
/// <paramref name="AnswersVersion"/> changes with every new version of the server: times a client
/// stored before may be wrong by then (a bug was fixed) and have to be asked for again.
/// </summary>
public sealed record AccessResponse(string AnswersVersion);

public sealed record LocationDataRequest(EDynamicPrayerTimeProviderType Provider, PlaceInput Place);

/// <summary>What the provider needs to know about the place; null if it does not know the place.</summary>
public sealed record LocationDataResponse(BaseLocationData? LocationData);

/// <summary>A mosque: the identifier to use in <c>/v1/prayer-times/mosque</c> and, where known, its name.</summary>
public sealed record MosqueResponse(string ExternalId, string? Name);

/// <summary>
/// A place as the place look ups return it (same fields as the place API), plus its IANA time zone
/// (e.g. "Europe/Vienna", the <c>name</c> of <c>/v1/timezone</c>).
/// </summary>
public sealed record PlaceInput(
    string ExternalId,
    decimal Latitude,
    decimal Longitude,
    string LanguageCode,
    string? Country,
    string? State,
    string? City,
    string? CityDistrict,
    string? PostCode,
    string? Street,
    string Timezone);

public sealed record DynamicPrayerTimesResponse(
    EDynamicPrayerTimeProviderType Provider,
    string Date,
    string Timezone,
    List<PrayerTimeOutput> Times);

/// <summary>A time with its offset, e.g. "2026-12-19T06:12:00+01:00" (minute adjustment applied).</summary>
public sealed record PrayerTimeOutput(string TimeType, string Time);

/// <summary>Times of a mosque for one day, local times of the mosque ("HH:mm"), null if not given.</summary>
public sealed record MosquePrayerTimesResponse(
    EMosquePrayerTimeProviderType Provider,
    string ExternalId,
    string Date,
    string? Fajr,
    string? Shuruq,
    string? Dhuhr,
    string? Asr,
    string? Maghrib,
    string? Isha,
    string? Jumuah,
    string? Jumuah2,
    string? FajrCongregation,
    string? DhuhrCongregation,
    string? AsrCongregation,
    string? MaghribCongregation,
    string? IshaCongregation);
