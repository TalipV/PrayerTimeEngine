using System.Globalization;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi.DTOs;

namespace PrayerTimeEngine.Core.Domain.PlaceManagement.Services;

/// <summary>
/// Place search and look ups through the app's own place API (<c>Server/Api</c>). The API talks to
/// LocationIQ, filters and converts the places and caches them; this class only copies the answers into
/// the app's models. Rate limits are handled by the HTTP pipeline of the client (see <c>ApiThrottle</c>).
/// </summary>
public class PlaceService(IPlaceApiService placeApiService) : IPlaceService
{
    public async Task<ProfilePlaceInfo> GetTimezoneInfo(BasicPlaceInfo basicPlaceInfo, CancellationToken cancellationToken)
    {
        PlaceApiTimezoneDTO timezone =
            await placeApiService.GetTimezoneAsync(
                basicPlaceInfo.Latitude,
                basicPlaceInfo.Longitude,
                cancellationToken).ConfigureAwait(false);

        return new ProfilePlaceInfo()
        {
            ExternalID = basicPlaceInfo.ExternalID,
            Longitude = basicPlaceInfo.Longitude,
            Latitude = basicPlaceInfo.Latitude,
            InfoLanguageCode = basicPlaceInfo.InfoLanguageCode,
            Country = basicPlaceInfo.Country,
            City = basicPlaceInfo.City,
            CityDistrict = basicPlaceInfo.CityDistrict,
            PostCode = basicPlaceInfo.PostCode,
            Street = basicPlaceInfo.Street,
            TimezoneInfo = new TimezoneInfo
            {
                DisplayName = timezone.ShortName,
                Name = timezone.Name,
                UtcOffsetSeconds = timezone.UtcOffsetSeconds
            }
        };
    }

    public async Task<List<BasicPlaceInfo>> SearchPlacesAsync(string searchTerm, string language, CancellationToken cancellationToken)
    {
        List<PlaceApiPlaceDTO> places = await placeApiService.SearchPlacesAsync(
                searchTerm,
                language,
                cancellationToken).ConfigureAwait(false);

        return [.. places.Select(ToBasicPlaceInfo)];
    }

    public async Task<BasicPlaceInfo> GetPlaceBasedOnPlace(BasicPlaceInfo inputPlace, string language, CancellationToken cancellationToken)
    {
        PlaceApiPlaceDTO place = await placeApiService.GetSpecificPlaceAsync(
                inputPlace.Latitude,
                inputPlace.Longitude,
                inputPlace.ExternalID,
                language,
                cancellationToken).ConfigureAwait(false);

        return ToBasicPlaceInfo(place);
    }

    private static BasicPlaceInfo ToBasicPlaceInfo(PlaceApiPlaceDTO place)
    {
        return new BasicPlaceInfo
        {
            ExternalID = place.ExternalID,
            Longitude = decimal.Parse(place.Longitude, CultureInfo.InvariantCulture),
            Latitude = decimal.Parse(place.Latitude, CultureInfo.InvariantCulture),
            InfoLanguageCode = place.LanguageCode,
            Country = place.Country!,
            State = place.State,
            City = place.City!,
            CityDistrict = place.CityDistrict,
            PostCode = place.PostCode,
            Street = place.Street
        };
    }
}
