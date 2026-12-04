using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models.DTOs;
using Refit;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;

/// <summary>
/// Elevation API of Open-Meteo (Copernicus DEM GLO-90, 90 m resolution), free and without a key.
/// </summary>
public interface IOpenMeteoApiClient
{
    /// <param name="latitudes">Up to 100 latitudes in degrees, separated by commas.</param>
    /// <param name="longitudes">The longitudes of the same points, separated by commas.</param>
    [Get("/v1/elevation")]
    Task<OpenMeteoElevationResponseDTO> GetElevationsAsync(
        [AliasAs("latitude")] string latitudes,
        [AliasAs("longitude")] string longitudes,
        CancellationToken cancellationToken);
}
