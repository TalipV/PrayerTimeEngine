using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ.DTOs;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ;

/// <summary>
/// The place API answered by C# itself, for the ASP.NET Core server: it asks LocationIQ directly and
/// converts the answers into the same shapes the Cloudflare Worker (Server/Api) returns. Rate limits
/// are handled by the HTTP pipeline of the LocationIQ client (see <c>ApiThrottle</c>).
/// </summary>
public class LocationIQPlaceApiService(
        ILocationIQApiClient locationIQApiClient,
        string apiKey
    ) : IPlaceApiService
{
    public async Task<List<PlaceApiPlaceDTO>> SearchPlacesAsync(string searchTerm, string language, CancellationToken cancellationToken)
    {
        List<LocationIQPlace> places;
        try
        {
            places = await locationIQApiClient.GetPlacesAsync(language, searchTerm, apiKey, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalServiceException ex) when (ex.Failure == EExternalServiceFailure.NotFound)
        {
            // LocationIQ answers 404 when it finds nothing
            return [];
        }

        return [.. places
            .Select(x => ToPlace(x, language))
            .Where(x => !string.IsNullOrWhiteSpace(x.City) && !string.IsNullOrWhiteSpace(x.Country))];
    }

    public async Task<PlaceApiPlaceDTO> GetSpecificPlaceAsync(decimal latitude, decimal longitude, string osmID, string language, CancellationToken cancellationToken)
    {
        LocationIQPlace place = await locationIQApiClient
            .GetSpecificPlaceAsync(language, latitude, longitude, osmID, apiKey, cancellationToken)
            .ConfigureAwait(false);

        return ToPlace(place, language);
    }

    public async Task<PlaceApiTimezoneDTO> GetTimezoneAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        LocationIQTimezoneResponseDTO response = await locationIQApiClient
            .GetTimezoneAsync(latitude, longitude, apiKey, cancellationToken)
            .ConfigureAwait(false);

        return new PlaceApiTimezoneDTO
        {
            Name = response.LocationIQTimezone.Name,
            ShortName = response.LocationIQTimezone.ShortName,
            UtcOffsetSeconds = response.LocationIQTimezone.OffsetSeconds
        };
    }

    public async Task<PlaceApiCityOutlineDTO> GetCityOutlineAsync(decimal latitude, decimal longitude, CancellationToken cancellationToken)
    {
        LocationIQOutlineResponseDTO response = await locationIQApiClient
            .GetCityOutlineAsync(latitude, longitude, apiKey, cancellationToken)
            .ConfigureAwait(false);

        return new PlaceApiCityOutlineDTO
        {
            DisplayName = response.DisplayName,
            GeoJson = response.GeoJson
        };
    }

    /// <summary>
    /// LocationIQ leaves out every address part it does not have, e.g. the district, post code and
    /// street when a whole city ("Wiesbaden") is selected. Those parts become empty texts because the
    /// app's database columns do not allow NULL. Country, state and city stay null: places without city
    /// or country are filtered out of the search, and the providers fall back from a missing city to the
    /// state. Same rules as <c>toPlace</c> in Server/Api/src/places.ts.
    /// </summary>
    private static PlaceApiPlaceDTO ToPlace(LocationIQPlace place, string languageCode)
    {
        LocationIQAddress? address = place.Address;

        return new PlaceApiPlaceDTO
        {
            ExternalID = place.OsmID,
            Latitude = place.Latitude,
            Longitude = place.Longitude,
            LanguageCode = languageCode,
            Country = address?.Country,
            State = address?.State,
            City = address?.City,
            CityDistrict = address?.Suburb ?? address?.Neighbourhood ?? string.Empty,
            PostCode = address?.Postcode ?? string.Empty,
            Street = $"{address?.Road} {address?.HouseNumber}".Trim()
        };
    }
}
