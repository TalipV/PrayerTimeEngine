namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// The solar phenomena calculated by Acaroğlu's algorithm, in the order of the columns of Table B.1
/// of the dissertation, followed by two times that are not among its 17 columns.
/// </summary>
public enum EAcarogluTime
{
    /// <summary>al-imsāk: break of true dawn as the beginning of the fast (earliest time).</summary>
    Imsak = 0,

    /// <summary>al-ṣubḥ: break of true dawn as the beginning of the morning prayer (latest time).</summary>
    Subh = 1,

    /// <summary>al-isfār: it has become bright.</summary>
    Isfar = 2,

    /// <summary>al-shurūq: the upper limb of the sun appears, end of the morning prayer.</summary>
    Shuruq = 3,

    /// <summary>al-ishrāq: the sun has risen a spear's length.</summary>
    Ishraq = 4,

    /// <summary>al-ḍaḥwat al-kubrā: half of the time between al-imsāk and al-maghrib.</summary>
    DahwaKubra = 5,

    /// <summary>al-istiwāʾ: beginning of the perceptible meridian passage.</summary>
    Istiwa = 6,

    /// <summary>al-ẓuhr (al-zawāl): end of the perceptible meridian passage.</summary>
    Dhuhr = 7,

    /// <summary>al-ʿaṣr al-awwal: shadows have grown by the length of their object.</summary>
    AsrAwwal = 8,

    /// <summary>al-ʿaṣr al-thānī: shadows have grown by twice the length of their object.</summary>
    AsrThani = 9,

    /// <summary>al-iṣfirār: the sun has sunk to a spear's length and turns yellow.</summary>
    Isfirar = 10,

    /// <summary>al-maghrib: the upper limb of the sun has disappeared.</summary>
    Maghrib = 11,

    /// <summary>ishtibāk al-nujūm: the stars intermingle.</summary>
    IshtibakNujum = 12,

    /// <summary>al-ʿishāʾ al-awwal: the red twilight (al-shafaq al-aḥmar) has disappeared.</summary>
    IshaAwwal = 13,

    /// <summary>al-ʿishāʾ al-thānī: the white twilight (al-shafaq al-abyaḍ) has disappeared.</summary>
    IshaThani = 14,

    /// <summary>thuluth al-layl: first third of the time between al-maghrib and the next al-imsāk.</summary>
    ThuluthLayl = 15,

    /// <summary>niṣf al-layl: half of the time between al-maghrib and the next al-imsāk.</summary>
    NisfLayl = 16,

    /// <summary>
    /// The Qibla time: the sun stands exactly in the direction of the Kaaba (Eq. 5.18 to 5.23,
    /// PDF 190-191). Calculated by the dissertation, but not a column of Table B.1.
    /// </summary>
    Qibla = 17,

    /// <summary>
    /// The sun at a freely chosen altitude before its meridian passage. Not a phenomenon of the
    /// dissertation: only the way of calculating a time from an altitude is taken from it
    /// (docs/acaroglu/decisions.md, D-031).
    /// </summary>
    MorningDegree = 18,
}
