using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models.DTOs;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ.DTOs;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;

/// <summary>
/// Outline of the city from OpenStreetMap (through LocationIQ, which runs the Nominatim software the
/// dissertation uses) and elevations from the Open-Meteo elevation API (Copernicus DEM).
/// </summary>
/// <remarks>
/// <para>
/// The procedure is the one of the dissertation, section 4.2.2: the highest elevation within the
/// border of the city (r_max), the distance to the visible horizon from there (Eq. 4.77) and the
/// lowest elevation within that distance (r_top), repeated with the local height until it no longer
/// changes.
/// </para>
/// <para>
/// The elevations are sampled on a grid, not searched exhaustively: a narrow summit or a narrow
/// valley between two samples is missed. The author corrects his heights by hand anyway
/// (docs/acaroglu/decisions.md, D-010), so the values are meant to be checked by the user.
/// </para>
/// </remarks>
public class AcarogluGeometryService(
        ILocationIQApiService locationIQApiService,
        IOpenMeteoApiClient openMeteoApiClient,
        string locationIQApiKey,
        ILogger<AcarogluGeometryService> logger
    ) : IAcarogluGeometryService
{
    /// <summary>Samples per side of the grid over the city, i.e. at most 18 x 18 points.</summary>
    private const int CityGridSize = 18;

    /// <summary>
    /// Samples per side of the finer grids around the highest point that was found, and how often the
    /// search is refined: from about 2 km between two samples in a city of the size of Berlin to about
    /// 50 m. One request per refinement.
    /// </summary>
    private const int RefinementGridSize = 10;

    private const int RefinementCount = 2;

    /// <summary>Samples per side of the grid over the visible horizon.</summary>
    private const int HorizonGridSize = 20;

    /// <summary>The elevation API accepts up to 100 coordinates per request.</summary>
    private const int CoordinatesPerRequest = 100;

    private const double KilometersPerDegree = 111.195;
    private const double RadiansPerDegree = Math.PI / 180.0;

    public async Task<AcarogluCityOutline> GetCityOutlineAsync(BasicPlaceInfo place, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(place);

        var center = new Coordinate((double)place.Latitude, (double)place.Longitude);
        List<Coordinate>? border = await GetBorder(place, center, cancellationToken).ConfigureAwait(false);

        double south = border?.Min(x => x.Latitude) ?? center.Latitude;
        double north = border?.Max(x => x.Latitude) ?? center.Latitude;
        double west = border?.Min(x => x.Longitude) ?? center.Longitude;
        double east = border?.Max(x => x.Longitude) ?? center.Longitude;

        (double Highest, double Horizon)? elevations = await GetElevations(place, center, border, south, north, west, east, cancellationToken).ConfigureAwait(false);

        return new AcarogluCityOutline(
            new AcarogluCityGeometry(south, north, west, east, elevations?.Highest ?? 0.0, elevations?.Horizon ?? 0.0),
            HasOutline: border is not null,
            HasElevations: elevations is not null);
    }

    /// <summary>
    /// The border of the city around the place, or null if it could not be determined.
    /// </summary>
    private async Task<List<Coordinate>?> GetBorder(BasicPlaceInfo place, Coordinate center, CancellationToken cancellationToken)
    {
        try
        {
            LocationIQOutlineResponseDTO response = await locationIQApiService
                .GetCityOutlineAsync(place.Latitude, place.Longitude, locationIQApiKey, cancellationToken)
                .ConfigureAwait(false);

            List<List<Coordinate>> polygons = ReadPolygons(response.GeoJson);

            if (polygons.Count == 0)
            {
                logger.LogWarning("No outline of the city found for '{Place}': it is treated as a single point", place.DisplayText);
                return null;
            }

            // A city can consist of several separate areas (the dissertation names Hamburg with its
            // islands in the North Sea). The area the place lies in is the city; if the place lies
            // in none of them, the one with the most border points.
            return polygons.FirstOrDefault(x => IsInside(center, x))
                ?? polygons.MaxBy(x => x.Count);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Outline of the city for '{Place}' could not be determined: it is treated as a single point", place.DisplayText);
            return null;
        }
    }

    /// <summary>
    /// Highest elevation within the city and the height of its topocentric horizon, or null if the
    /// elevations could not be determined.
    /// </summary>
    private async Task<(double Highest, double Horizon)?> GetElevations(
        BasicPlaceInfo place,
        Coordinate center,
        List<Coordinate>? border,
        double south,
        double north,
        double west,
        double east,
        CancellationToken cancellationToken)
    {
        try
        {
            // highest point within the border (Eq. 4.95 and 4.96)
            List<Coordinate> cityPoints = [center];

            if (border is not null)
            {
                cityPoints.AddRange(CreateGrid(south, north, west, east, CityGridSize).Where(x => IsInside(x, border)));
            }

            List<(Coordinate Point, double Elevation)> citySamples = await GetSamples(cityPoints, cancellationToken).ConfigureAwait(false);
            (Coordinate highestPoint, double highest) = citySamples.MaxBy(x => x.Elevation);

            // a summit is narrower than the grid: search again around the highest sample, each time
            // within the distance between two samples of the search before
            if (border is not null)
            {
                double latitudeStep = (north - south) / (CityGridSize - 1);
                double longitudeStep = (east - west) / (CityGridSize - 1);

                for (int i = 0; i < RefinementCount; i++)
                {
                    List<Coordinate> finerPoints =
                        [.. CreateGrid(
                                highestPoint.Latitude - latitudeStep,
                                highestPoint.Latitude + latitudeStep,
                                highestPoint.Longitude - longitudeStep,
                                highestPoint.Longitude + longitudeStep,
                                RefinementGridSize)
                            .Where(x => IsInside(x, border))];

                    if (finerPoints.Count == 0)
                    {
                        break;
                    }

                    citySamples.AddRange(await GetSamples(finerPoints, cancellationToken).ConfigureAwait(false));
                    (highestPoint, highest) = citySamples.MaxBy(x => x.Elevation);

                    latitudeStep = 2.0 * latitudeStep / (RefinementGridSize - 1);
                    longitudeStep = 2.0 * longitudeStep / (RefinementGridSize - 1);
                }
            }

            if (highest <= 0.0)
            {
                return (highest, highest);
            }

            // lowest point within the distance to the visible horizon around it (Eq. 4.77, 4.98)
            double horizonDistance = GetHorizonDistance(highest);
            double latitudeSpan = horizonDistance / KilometersPerDegree;
            double longitudeSpan = latitudeSpan / Math.Cos(highestPoint.Latitude * RadiansPerDegree);

            List<Coordinate> horizonPoints =
                [.. CreateGrid(
                        highestPoint.Latitude - latitudeSpan,
                        highestPoint.Latitude + latitudeSpan,
                        highestPoint.Longitude - longitudeSpan,
                        highestPoint.Longitude + longitudeSpan,
                        HorizonGridSize)
                    .Where(x => GetDistance(x, highestPoint) <= horizonDistance)];

            List<(Coordinate Point, double Elevation)> samples = await GetSamples(horizonPoints, cancellationToken).ConfigureAwait(false);
            samples.AddRange(citySamples);

            // The distance to the horizon depends on the local height, which in turn depends on the
            // horizon: repeated until the local height no longer changes (section 4.2.2). The radius
            // only shrinks, so the samples that are already there are enough.
            double horizon = highest;

            for (int i = 0; i < 10; i++)
            {
                double lowest = samples
                    .Where(x => GetDistance(x.Point, highestPoint) <= horizonDistance)
                    .Min(x => x.Elevation);

                // a horizon below the sea level does not exist; the sea is the lowest one
                lowest = Math.Clamp(lowest, 0.0, highest);

                bool isUnchanged = Math.Abs(lowest - horizon) < 0.5;
                horizon = lowest;

                if (isUnchanged)
                {
                    break;
                }

                horizonDistance = GetHorizonDistance(highest - horizon);
            }

            return (highest, horizon);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(exception, "Elevations for '{Place}' could not be determined: no height corrections are applied", place.DisplayText);
            return null;
        }
    }

    private async Task<List<(Coordinate Point, double Elevation)>> GetSamples(List<Coordinate> points, CancellationToken cancellationToken)
    {
        var samples = new List<(Coordinate Point, double Elevation)>(points.Count);

        foreach (Coordinate[] chunk in points.Chunk(CoordinatesPerRequest))
        {
            OpenMeteoElevationResponseDTO response = await openMeteoApiClient
                .GetElevationsAsync(
                    string.Join(',', chunk.Select(x => x.Latitude.ToString("0.#####", CultureInfo.InvariantCulture))),
                    string.Join(',', chunk.Select(x => x.Longitude.ToString("0.#####", CultureInfo.InvariantCulture))),
                    cancellationToken)
                .ConfigureAwait(false);

            if (response.Elevation is null || response.Elevation.Count != chunk.Length)
            {
                throw new InvalidOperationException($"The elevation service answered {response.Elevation?.Count ?? 0} elevations for {chunk.Length} coordinates.");
            }

            samples.AddRange(chunk.Zip(response.Elevation));
        }

        return samples;
    }

    /// <summary>Distance to the visible horizon in km for a local height in metres (Eq. 4.77).</summary>
    private static double GetHorizonDistance(double localHeight)
    {
        return 3.83 * Math.Sqrt(Math.Max(0.0, localHeight));
    }

    private static IEnumerable<Coordinate> CreateGrid(double south, double north, double west, double east, int size)
    {
        for (int row = 0; row < size; row++)
        {
            for (int column = 0; column < size; column++)
            {
                yield return new Coordinate(
                    south + ((north - south) * row / (size - 1)),
                    west + ((east - west) * column / (size - 1)));
            }
        }
    }

    /// <summary>Distance in km; precise enough over the few dozen kilometres it is used for.</summary>
    private static double GetDistance(Coordinate first, Coordinate second)
    {
        double northSouth = (first.Latitude - second.Latitude) * KilometersPerDegree;
        double eastWest = (first.Longitude - second.Longitude) * KilometersPerDegree
            * Math.Cos((first.Latitude + second.Latitude) / 2.0 * RadiansPerDegree);

        return Math.Sqrt((northSouth * northSouth) + (eastWest * eastWest));
    }

    /// <summary>Even-odd rule: a ray to the east crosses the border an odd number of times.</summary>
    private static bool IsInside(Coordinate point, List<Coordinate> border)
    {
        bool isInside = false;

        for (int i = 0, j = border.Count - 1; i < border.Count; j = i++)
        {
            Coordinate current = border[i];
            Coordinate previous = border[j];

            if ((current.Latitude > point.Latitude) != (previous.Latitude > point.Latitude)
                && point.Longitude < current.Longitude
                    + ((previous.Longitude - current.Longitude) * (point.Latitude - current.Latitude) / (previous.Latitude - current.Latitude)))
            {
                isInside = !isInside;
            }
        }

        return isInside;
    }

    /// <summary>
    /// The outer borders of a GeoJSON geometry of the type Polygon or MultiPolygon. Every other
    /// type (a place that is only known as a point or a line) gives no border.
    /// </summary>
    private static List<List<Coordinate>> ReadPolygons(JsonElement? geoJson)
    {
        if (geoJson is not JsonElement geometry
            || geometry.ValueKind != JsonValueKind.Object
            || !geometry.TryGetProperty("type", out JsonElement type)
            || !geometry.TryGetProperty("coordinates", out JsonElement coordinates))
        {
            return [];
        }

        return type.GetString() switch
        {
            "Polygon" => [ReadOuterRing(coordinates)],
            "MultiPolygon" => [.. coordinates.EnumerateArray().Select(ReadOuterRing)],
            _ => [],
        };
    }

    /// <summary>The first ring of a polygon is its outer border, the others are holes.</summary>
    private static List<Coordinate> ReadOuterRing(JsonElement polygon)
    {
        // GeoJSON positions are [longitude, latitude]
        return [.. polygon[0].EnumerateArray().Select(x => new Coordinate(x[1].GetDouble(), x[0].GetDouble()))];
    }

    private readonly record struct Coordinate(double Latitude, double Longitude);
}
