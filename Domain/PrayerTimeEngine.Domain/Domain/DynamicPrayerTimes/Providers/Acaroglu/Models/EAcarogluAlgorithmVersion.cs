namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// Which state of Acaroğlu's algorithm is calculated (docs/acaroglu/decisions.md, D-005).
/// </summary>
public enum EAcarogluAlgorithmVersion
{
    /// <summary>
    /// The dissertation with the author's corrections to the first edition: corrected Table 4.1 with
    /// four Fourier terms and the corrected reference latitudes of the aqrab al-bilād method.
    /// </summary>
    Corrected = 0,

    /// <summary>
    /// The dissertation as submitted. Reproduces its Table 6.2 and its Appendix B.
    /// </summary>
    Dissertation = 1,
}
