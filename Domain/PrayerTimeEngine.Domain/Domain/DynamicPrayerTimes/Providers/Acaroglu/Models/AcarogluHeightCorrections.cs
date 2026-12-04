namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// Heights of cities that are known better than the automatic determination finds them. A city that
/// is listed here gets these heights instead of the ones from the elevation service.
/// </summary>
/// <remarks>
/// <para>
/// Why this exists: the dissertation determines the heights with the help of satellite images and by
/// hand (section 4.2.2), and its results cannot always be reproduced from a public elevation model.
/// For Berlin the elevation service gives 115 m over 27 m, the dissertation calculates with 117.6 m
/// over 0 m. Measured with 110 m over 27 m (before the search for the highest point was refined),
/// about every twelfth time of the dissertation's Table B.1 was off by a minute or two
/// (docs/acaroglu/findings.md, F-11).
/// </para>
/// <para>
/// There is no input for the heights in the app yet (docs/acaroglu/open-questions.md, Q-17). Until
/// then this list is the place to set them: add an entry with the outermost coordinates of the city
/// as the outline service returns them.
/// </para>
/// </remarks>
public static class AcarogluHeightCorrections
{
    /// <summary>
    /// A city counts as the listed one if each of its four outermost coordinates differs by at most
    /// this many degrees (about 1 km) from the entry.
    /// </summary>
    public const double CoordinateTolerance = 0.01;

    public static IReadOnlyList<AcarogluHeightCorrection> Entries { get; } =
    [
        // Outermost coordinates: Eq. 4.91 to 4.94 (the southernmost latitude with the misprint of
        // the dissertation corrected, findings F-01). Heights: Eq. 4.96 to 4.99 give 118 m over 0 m;
        // the altitude of al-imsāk in Eq. 6.44 corresponds to 117.6 m, and only with that value
        // Table B.1 is reproduced (findings F-10).
        new(
            Name: "Berlin",
            SouthernmostLatitude: 52.0 + (20.0 / 60.0) + (17.68 / 3600.0),
            NorthernmostLatitude: 52.0 + (40.0 / 60.0) + (31.83 / 3600.0),
            WesternmostLongitude: 13.0 + (5.0 / 60.0) + (18.04 / 3600.0),
            EasternmostLongitude: 13.0 + (45.0 / 60.0) + (40.18 / 3600.0),
            HighestElevation: 117.6,
            HorizonElevation: 0.0),
    ];

    /// <summary>The entry for a city with these outermost coordinates, or null if it is not listed.</summary>
    public static AcarogluHeightCorrection? Find(AcarogluCityGeometry geometry)
    {
        ArgumentNullException.ThrowIfNull(geometry);

        return Entries.FirstOrDefault(x =>
            Math.Abs(x.SouthernmostLatitude - geometry.SouthernmostLatitude) <= CoordinateTolerance
            && Math.Abs(x.NorthernmostLatitude - geometry.NorthernmostLatitude) <= CoordinateTolerance
            && Math.Abs(x.WesternmostLongitude - geometry.WesternmostLongitude) <= CoordinateTolerance
            && Math.Abs(x.EasternmostLongitude - geometry.EasternmostLongitude) <= CoordinateTolerance);
    }
}

/// <summary>Known heights of one city.</summary>
/// <param name="Name">Name of the city, for the reader of the list only.</param>
/// <param name="SouthernmostLatitude">Latitude of the southernmost point in degrees, north positive.</param>
/// <param name="NorthernmostLatitude">Latitude of the northernmost point in degrees, north positive.</param>
/// <param name="WesternmostLongitude">Longitude of the westernmost point in degrees, east positive.</param>
/// <param name="EasternmostLongitude">Longitude of the easternmost point in degrees, east positive.</param>
/// <param name="HighestElevation">Highest elevation within the city in metres above sea level (r_max).</param>
/// <param name="HorizonElevation">Height of the topocentric horizon in metres above sea level (r_top).</param>
public sealed record AcarogluHeightCorrection(
    string Name,
    double SouthernmostLatitude,
    double NorthernmostLatitude,
    double WesternmostLongitude,
    double EasternmostLongitude,
    double HighestElevation,
    double HorizonElevation);
