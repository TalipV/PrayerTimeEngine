using NodaTime;
using NodaTime.Text;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

// The shapes of Presentation/PrayerTimeEngine.Api (Contracts/PrayerTimeContracts.cs), as the app sends and reads them.

internal sealed record BackendPlaceDTO(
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

internal sealed record BackendLocationDataRequestDTO(string Provider, BackendPlaceDTO Place);

internal sealed record BackendLocationDataDTO(BaseLocationData? LocationData);

internal sealed record BackendPrayerTimesRequestDTO(
    string Provider,
    string Date,
    string Timezone,
    BaseLocationData LocationData,
    List<GenericSettingConfiguration> Configurations);

internal sealed record BackendDerivedTimesRequestDTO(
    string Timezone,
    List<BackendPrayerTimeDTO> Times,
    List<GenericSettingConfiguration> Configurations);

internal sealed record BackendProfileTimesRequestDTO(
    string Timezone,
    List<BaseLocationData> LocationData,
    List<GenericSettingConfiguration> Configurations);

internal sealed record BackendAccessDTO(string AnswersVersion);

internal sealed record BackendPrayerTimesDTO(List<BackendPrayerTimeDTO> Times)
{
    /// <summary>A time this version of the app does not know (a newer server) is left out.</summary>
    public List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> ToTimes(DateTimeZone zone)
    {
        return [.. Times
            .Where(x => Enum.TryParse<ETimeType>(x.TimeType, out _))
            .Select(x => (Enum.Parse<ETimeType>(x.TimeType), OffsetDateTimePattern.ExtendedIso.Parse(x.Time).GetValueOrThrow().InZone(zone)))];
    }
}

internal sealed record BackendPrayerTimeDTO(string TimeType, string Time);

internal sealed record BackendMosqueDTO(string ExternalId, string? Name);

internal sealed record BackendMosqueTimesDTO(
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
