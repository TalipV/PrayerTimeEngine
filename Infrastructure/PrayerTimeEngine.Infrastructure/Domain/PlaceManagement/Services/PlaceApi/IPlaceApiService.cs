using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;
using Refit;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi;

/// <summary>
/// The place look ups of the app's own API (Presentation/PrayerTimeEngine.Api). It holds the LocationIQ
/// key, converts the LocationIQ answers into these shapes and caches them for all users.
/// </summary>
public interface IPlaceApiService
{
    [Get("/v1/places/search")]
    Task<List<PlaceApiPlaceDTO>> SearchPlacesAsync(
        [AliasAs("q")] string searchTerm,
        [AliasAs("lang")] string language,
        CancellationToken cancellationToken);

    [Get("/v1/places/reverse")]
    Task<PlaceApiPlaceDTO> GetSpecificPlaceAsync(
        [AliasAs("lat")] decimal latitude,
        [AliasAs("lon")] decimal longitude,
        [AliasAs("osmId")] string osmID,
        [AliasAs("lang")] string language,
        CancellationToken cancellationToken);

    [Get("/v1/timezone")]
    Task<PlaceApiTimezoneDTO> GetTimezoneAsync(
        [AliasAs("lat")] decimal latitude,
        [AliasAs("lon")] decimal longitude,
        CancellationToken cancellationToken);

    /// <summary>
    /// The city (zoom level 10 of Nominatim) around a point, with its border as GeoJSON.
    /// </summary>
    [Get("/v1/city-outline")]
    Task<PlaceApiCityOutlineDTO> GetCityOutlineAsync(
        [AliasAs("lat")] decimal latitude,
        [AliasAs("lon")] decimal longitude,
        CancellationToken cancellationToken);
}
