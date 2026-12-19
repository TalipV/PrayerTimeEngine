using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;

namespace PrayerTimeEngine.Api.Contracts;

/// <summary>
/// Times of one provider for one day and place. <see cref="Configurations"/> are the app's settings per
/// time (polymorphic, e.g. <c>{"$type":"MuwaqqitDegreeConfig", "timeType":"FajrGhalas", "source":"Muwaqqit", "degree":-8.5}</c>);
/// every configuration must name <see cref="Provider"/> as its source.
/// </summary>
public sealed record DynamicPrayerTimesRequest(
    EDynamicPrayerTimeProviderType Provider,
    string Date,
    PlaceInput Place,
    List<GenericSettingConfiguration> Configurations);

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
