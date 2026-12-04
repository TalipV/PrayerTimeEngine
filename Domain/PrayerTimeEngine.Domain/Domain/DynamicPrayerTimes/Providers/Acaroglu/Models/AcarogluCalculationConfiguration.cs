using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// Configuration of a time that is calculated locally after Acaroğlu's dissertation.
/// </summary>
public class AcarogluCalculationConfiguration : GenericSettingConfiguration
{
    /// <summary>
    /// Altitude of <see cref="ETimeType.FajrKaraha"/> where nothing else is chosen. The same value
    /// the app starts with for that time elsewhere; not from the dissertation.
    /// </summary>
    public const double DefaultDegree = -4.0;

    public override EDynamicPrayerTimeProviderType Source => EDynamicPrayerTimeProviderType.Acaroglu;

    /// <summary>
    /// Decides which twilight ends the evening prayer and begins the night prayer. Without effect
    /// on all other times.
    /// </summary>
    public EAcarogluTwilight Twilight { get; init; } = EAcarogluTwilight.Ahmar;

    public EAcarogluAlgorithmVersion Version { get; init; } = EAcarogluAlgorithmVersion.Corrected;

    /// <summary>
    /// Method for an artificial time where the twilight persists through the night.
    /// </summary>
    public EAcarogluHighLatitudeMethod HighLatitudeMethod { get; init; } = EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba;

    /// <summary>
    /// What counts as the nearest place for the aqrab al-bilād methods.
    /// </summary>
    public EAcarogluReferencePlace ReferencePlace { get; init; } = EAcarogluReferencePlace.FirstThirdOfNightAllYear;

    /// <summary>
    /// Latitude in degrees for <see cref="EAcarogluReferencePlace.CustomLatitude"/>.
    /// </summary>
    public double? CustomReferenceLatitude { get; init; }

    /// <summary>
    /// Whether the earliest or the latest time of the phenomenon within the place is taken. The
    /// default is what the dissertation chooses for the phenomenon.
    /// </summary>
    public EAcarogluExtremeTime ExtremeTime { get; init; } = EAcarogluExtremeTime.AsInDissertation;

    /// <summary>
    /// Altitude of the sun in degrees for <see cref="ETimeType.FajrKaraha"/>, the only time of this
    /// source that the dissertation has no phenomenon for. Without effect on all other times.
    /// </summary>
    public double Degree { get; init; } = DefaultDegree;

    #region System.Object overrides

    public override bool Equals(object? obj)
    {
        if (obj is not AcarogluCalculationConfiguration other)
        {
            return false;
        }

        return base.Equals(other)
            && Twilight == other.Twilight
            && Version == other.Version
            && HighLatitudeMethod == other.HighLatitudeMethod
            && ReferencePlace == other.ReferencePlace
            && CustomReferenceLatitude == other.CustomReferenceLatitude
            && ExtremeTime == other.ExtremeTime
            && Degree == other.Degree;
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(base.GetHashCode(), Twilight, Version, HighLatitudeMethod, ReferencePlace, CustomReferenceLatitude, ExtremeTime, Degree);
    }

    public override string ToString()
    {
        return $"{base.ToString()}, Twilight: {Twilight}, Version: {Version}, High latitudes: {HighLatitudeMethod}, Reference: {ReferencePlace} {CustomReferenceLatitude}, Extreme: {ExtremeTime}, Degree: {Degree}";
    }

    #endregion System.Object overrides
}
