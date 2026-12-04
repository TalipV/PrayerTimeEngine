namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// What Acaroğlu's algorithm needs to know about a place: its outermost coordinates and its heights
/// (dissertation, sections 4.2.1.1 and 4.2.2). For a single point the minimum equals the maximum and
/// both elevations are equal.
/// </summary>
/// <param name="SouthernmostLatitude">Latitude of the southernmost point in degrees, north positive.</param>
/// <param name="NorthernmostLatitude">Latitude of the northernmost point in degrees, north positive.</param>
/// <param name="WesternmostLongitude">Longitude of the westernmost point in degrees, east positive.</param>
/// <param name="EasternmostLongitude">Longitude of the easternmost point in degrees, east positive.</param>
/// <param name="HighestElevation">Highest elevation within the place in metres above sea level (r_max).</param>
/// <param name="HorizonElevation">
/// Height of the topocentric horizon in metres above sea level (r_top): the lowest elevation within the
/// distance to the visible horizon around the highest point.
/// </param>
public sealed record AcarogluCityGeometry(
    double SouthernmostLatitude,
    double NorthernmostLatitude,
    double WesternmostLongitude,
    double EasternmostLongitude,
    double HighestElevation,
    double HorizonElevation)
{
    /// <summary>Local height r_loc of the highest point above the topocentric horizon in metres.</summary>
    public double LocalHeight => Math.Max(0.0, HighestElevation - HorizonElevation);

    /// <summary>A place that is treated as a single point at sea level without local heights.</summary>
    public static AcarogluCityGeometry ForPoint(double latitude, double longitude, double elevation = 0.0)
    {
        return new AcarogluCityGeometry(latitude, latitude, longitude, longitude, elevation, elevation);
    }
}
