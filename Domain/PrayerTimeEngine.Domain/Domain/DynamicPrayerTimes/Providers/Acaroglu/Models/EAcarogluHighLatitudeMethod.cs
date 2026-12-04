namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// Method for an artificial time (taqdīr) where a prayer time is absent at high latitudes
/// (dissertation, section 6.1.2; docs/acaroglu/decisions.md, D-003).
/// </summary>
public enum EAcarogluHighLatitudeMethod
{
    /// <summary>
    /// The ratio between the time span and the length of the night at the nearest latitude with
    /// regular nights is applied to the local night (Eq. 6.24).
    /// </summary>
    AqrabAlBiladBiNisba = 0,

    /// <summary>
    /// Like <see cref="AqrabAlBiladBiNisba"/>, but the reference is the same place with the seasons
    /// inverted, i.e. with the declination of the sun negated (Eq. 6.29). Used by Appendix B.
    /// </summary>
    InikasAlFusul = 1,

    /// <summary>
    /// The time span of the nearest place with regular nights is adopted as it is (dissertation,
    /// summary of section 3.2.4). If the result is not before the next break of dawn, the ratio of
    /// <see cref="AqrabAlBiladBiNisba"/> is used instead, as the dissertation reports from some
    /// scholars (PDF 140) and of Ibn Ḥajar al-Haytamī (PDF 136).
    /// </summary>
    AqrabAlBilad = 2,

    /// <summary>
    /// The time span of the nearest place with regular nights is adopted as it is, always, also
    /// when the result is not before the next break of dawn. The dissertation reports an opinion
    /// that does not object to such a time, and the objection to it (PDF 138); the option was
    /// asked for by Talip (docs/acaroglu/decisions.md, D-030).
    /// </summary>
    AqrabAlBiladAlways = 3,
}
