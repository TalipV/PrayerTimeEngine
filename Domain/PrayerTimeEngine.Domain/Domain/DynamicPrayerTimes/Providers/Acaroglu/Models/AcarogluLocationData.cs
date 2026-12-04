using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// What the local calculation after Acaroğlu needs to know about the place of a profile: the
/// outermost coordinates of the city and its heights (see <see cref="AcarogluCityGeometry"/>).
/// </summary>
public class AcarogluLocationData : BaseLocationData
{
    public required double SouthernmostLatitude { get; init; }
    public required double NorthernmostLatitude { get; init; }
    public required double WesternmostLongitude { get; init; }
    public required double EasternmostLongitude { get; init; }

    /// <summary>Highest elevation within the city in metres above sea level (r_max).</summary>
    public required double HighestElevation { get; set; }

    /// <summary>Height of the topocentric horizon in metres above sea level (r_top).</summary>
    public required double HorizonElevation { get; set; }

    public required string TimezoneName { get; init; }

    /// <summary>
    /// The outline of the city was found. Otherwise the place is treated as a single point.
    /// </summary>
    public bool HasOutline { get; init; }

    /// <summary>
    /// The elevations were determined. Otherwise both are zero, i.e. no height corrections are applied.
    /// </summary>
    public bool HasElevations { get; init; }

    /// <summary>
    /// The elevations are the ones listed for this city in <see cref="AcarogluHeightCorrections"/>, not the
    /// ones the elevation service found.
    /// </summary>
    public bool HasListedElevations { get; init; }

    public override EDynamicPrayerTimeProviderType Source => EDynamicPrayerTimeProviderType.Acaroglu;

    public AcarogluCityGeometry ToGeometry()
    {
        return new AcarogluCityGeometry(
            SouthernmostLatitude,
            NorthernmostLatitude,
            WesternmostLongitude,
            EasternmostLongitude,
            HighestElevation,
            HorizonElevation);
    }

    #region System.Object overrides

    public override bool Equals(object? obj)
    {
        if (obj is not AcarogluLocationData other)
        {
            return false;
        }

        return SouthernmostLatitude == other.SouthernmostLatitude
            && NorthernmostLatitude == other.NorthernmostLatitude
            && WesternmostLongitude == other.WesternmostLongitude
            && EasternmostLongitude == other.EasternmostLongitude
            && HighestElevation == other.HighestElevation
            && HorizonElevation == other.HorizonElevation
            && TimezoneName == other.TimezoneName
            && HasOutline == other.HasOutline
            && HasElevations == other.HasElevations
            && HasListedElevations == other.HasListedElevations;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(
            HashCode.Combine(SouthernmostLatitude, NorthernmostLatitude, WesternmostLongitude, EasternmostLongitude),
            HighestElevation,
            HorizonElevation,
            TimezoneName,
            HasOutline,
            HasElevations,
            HasListedElevations);
    }

    public override string ToString()
    {
        return $"{Source}: {TimezoneName}, {SouthernmostLatitude}° to {NorthernmostLatitude}° / {WesternmostLongitude}° to {EasternmostLongitude}°, {HighestElevation} m over {HorizonElevation} m";
    }

    #endregion System.Object overrides
}
