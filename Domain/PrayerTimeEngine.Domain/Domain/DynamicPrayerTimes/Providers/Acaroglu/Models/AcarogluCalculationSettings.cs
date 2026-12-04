namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>Settings of one calculation with Acaroğlu's algorithm.</summary>
/// <param name="Version">State of the algorithm.</param>
/// <param name="HighLatitudeMethod">Method for artificial times.</param>
/// <param name="ReferencePlace">What counts as the nearest place for the aqrab al-bilād methods.</param>
/// <param name="CustomReferenceLatitude">
/// Latitude in degrees for <see cref="EAcarogluReferencePlace.CustomLatitude"/>; its sign is ignored.
/// </param>
/// <param name="MorningDegree">
/// Apparent altitude in degrees for <see cref="EAcarogluTime.MorningDegree"/>; without it that time
/// is not calculated.
/// </param>
public sealed record AcarogluCalculationSettings(
    EAcarogluAlgorithmVersion Version = EAcarogluAlgorithmVersion.Corrected,
    EAcarogluHighLatitudeMethod HighLatitudeMethod = EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba,
    EAcarogluReferencePlace ReferencePlace = EAcarogluReferencePlace.FirstThirdOfNightAllYear,
    double? CustomReferenceLatitude = null,
    double? MorningDegree = null);
