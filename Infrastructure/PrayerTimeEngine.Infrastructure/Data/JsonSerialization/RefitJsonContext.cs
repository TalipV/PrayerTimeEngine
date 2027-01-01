using System.Text.Json;
using System.Text.Json.Serialization;
using PrayerTimeEngine.Core.Domain.Backend;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Semerkand.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Models.DTOs;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ.DTOs;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;

namespace PrayerTimeEngine.Core.Data.JsonSerialization;

/// <summary>
/// Source-generated JSON metadata for every type the Refit clients receive.
/// Refit 17 no longer falls back to reflection-based System.Text.Json, so a type that is
/// missing here fails at runtime when its response is read. Add new response DTOs here.
/// </summary>
/// <remarks>
/// <see cref="JsonSerializerDefaults.Web"/> matches the options Refit 16 used by default
/// (case-insensitive property names, numbers readable from strings).
/// </remarks>
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
// Fazilet
[JsonSerializable(typeof(FaziletGetCountriesResponseDTO))]
[JsonSerializable(typeof(List<FaziletCityResponseDTO>))]
[JsonSerializable(typeof(FaziletGetTimesByCityIDResponseDTO))]
// Muwaqqit
[JsonSerializable(typeof(MuwaqqitPrayerTimesResponseDTO))]
// Semerkand
[JsonSerializable(typeof(List<SemerkandCountryResponseDTO>))]
[JsonSerializable(typeof(List<SemerkandCityResponseDTO>))]
[JsonSerializable(typeof(List<SemerkandPrayerTimesResponseDTO>))]
// Waqti
[JsonSerializable(typeof(WaqtiMonthPrayerTimesRequestDTO))]
[JsonSerializable(typeof(List<WaqtiDailyPrayerTimesResponseDTO>))]
// the app's own API: prayer times
[JsonSerializable(typeof(BackendLocationDataRequestDTO))]
[JsonSerializable(typeof(BackendLocationDataDTO))]
[JsonSerializable(typeof(BackendPrayerTimesRequestDTO))]
[JsonSerializable(typeof(BackendPrayerTimesDTO))]
[JsonSerializable(typeof(BackendDerivedTimesRequestDTO))]
[JsonSerializable(typeof(BackendProfileTimesRequestDTO))]
[JsonSerializable(typeof(BackendAccessDTO))]
[JsonSerializable(typeof(BackendMosqueDTO))]
[JsonSerializable(typeof(BackendMosqueTimesDTO))]
// the app's own API: places
[JsonSerializable(typeof(PlaceApiTimezoneDTO))]
[JsonSerializable(typeof(List<PlaceApiPlaceDTO>))]
[JsonSerializable(typeof(PlaceApiPlaceDTO))]
[JsonSerializable(typeof(PlaceApiCityOutlineDTO))]
// LocationIQ (only for the ASP.NET Core API, which asks LocationIQ itself)
[JsonSerializable(typeof(LocationIQTimezoneResponseDTO))]
[JsonSerializable(typeof(List<LocationIQPlace>))]
[JsonSerializable(typeof(LocationIQPlace))]
[JsonSerializable(typeof(LocationIQOutlineResponseDTO))]
// Open-Meteo
[JsonSerializable(typeof(OpenMeteoElevationResponseDTO))]
internal sealed partial class RefitJsonContext : JsonSerializerContext;
