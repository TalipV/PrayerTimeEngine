using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

namespace PrayerTimeEngine.Presentation.Localization;

/// <summary>
/// Translated display names for enum values of the domain, which must not be shown with their
/// code names (e.g. <see cref="ETimeSection.General"/> or <see cref="ETimeType.IshaFirstThird"/>).
/// </summary>
public static class LocalizedNames
{
    public static string GetSectionName(ETimeSection section)
    {
        return section switch
        {
            ETimeSection.Fajr => AppResources.Prayer_Fajr,
            ETimeSection.Duha => AppResources.Prayer_Duha,
            ETimeSection.Dhuhr => AppResources.Prayer_Dhuhr,
            ETimeSection.Asr => AppResources.Prayer_Asr,
            ETimeSection.Maghrib => AppResources.Prayer_Maghrib,
            ETimeSection.Isha => AppResources.Prayer_Isha,
            ETimeSection.General => AppResources.Prayer_General,
            _ => section.ToString()
        };
    }

    public static string GetTwilightName(EAcarogluTwilight twilight)
    {
        return twilight switch
        {
            EAcarogluTwilight.Ahmar => AppResources.Twilight_Ahmar,
            EAcarogluTwilight.Abyad => AppResources.Twilight_Abyad,
            _ => twilight.ToString(),
        };
    }

    public static string GetAlgorithmVersionName(EAcarogluAlgorithmVersion version)
    {
        return version switch
        {
            EAcarogluAlgorithmVersion.Corrected => AppResources.AlgorithmVersion_Corrected,
            EAcarogluAlgorithmVersion.Dissertation => AppResources.AlgorithmVersion_Dissertation,
            _ => version.ToString()
        };
    }

    public static string GetHighLatitudeMethodName(EAcarogluHighLatitudeMethod method)
    {
        return method switch
        {
            EAcarogluHighLatitudeMethod.AqrabAlBiladBiNisba => AppResources.HighLatitude_AqrabAlBiladBiNisba,
            EAcarogluHighLatitudeMethod.InikasAlFusul => AppResources.HighLatitude_InikasAlFusul,
            EAcarogluHighLatitudeMethod.AqrabAlBilad => AppResources.HighLatitude_AqrabAlBilad,
            EAcarogluHighLatitudeMethod.AqrabAlBiladAlways => AppResources.HighLatitude_AqrabAlBiladAlways,
            _ => method.ToString()
        };
    }

    public static string GetExtremeTimeName(EAcarogluExtremeTime extremeTime)
    {
        return extremeTime switch
        {
            EAcarogluExtremeTime.AsInDissertation => AppResources.ExtremeTime_AsInDissertation,
            EAcarogluExtremeTime.Earliest => AppResources.ExtremeTime_Earliest,
            EAcarogluExtremeTime.Latest => AppResources.ExtremeTime_Latest,
            _ => extremeTime.ToString()
        };
    }

    /// <summary>The name of a time with its section, e.g. "Fajr Start", for places where the section is not visible.</summary>
    public static string GetFullTimeTypeName(ETimeType timeType)
    {
        ETimeSection section = Enum.GetValues<ETimeSection>().FirstOrDefault(
            x => timeType.ToString().StartsWith(x.ToString(), StringComparison.Ordinal), ETimeSection.General);

        return section == ETimeSection.General
            ? GetTimeTypeName(timeType)
            : $"{GetSectionName(section)} {GetTimeTypeName(timeType)}";
    }

    /// <summary>
    /// The name of a time within its section, e.g. "Start" for <see cref="ETimeType.FajrStart"/>.
    /// Used where the section is already visible, like the tabs of the settings page.
    /// </summary>
    public static string GetTimeTypeName(ETimeType timeType)
    {
        return timeType switch
        {
            ETimeType.FajrStart or ETimeType.DuhaStart or ETimeType.DhuhrStart
                or ETimeType.AsrStart or ETimeType.MaghribStart or ETimeType.IshaStart => AppResources.TimeType_Start,
            ETimeType.FajrEnd or ETimeType.DuhaEnd or ETimeType.DhuhrEnd
                or ETimeType.AsrEnd or ETimeType.MaghribEnd or ETimeType.IshaEnd => AppResources.TimeType_End,
            ETimeType.FajrGhalas => AppResources.SubTime_Ghalas,
            ETimeType.FajrKaraha or ETimeType.AsrKaraha => AppResources.SubTime_Karaha,
            ETimeType.DuhaQuarterOfDay => AppResources.SubTime_Quarter,
            ETimeType.DuhaHalfOfDay => AppResources.SubTime_Half,
            ETimeType.AsrMithlayn => AppResources.SubTime_Mithlayn,
            ETimeType.MaghribSufficientTime => AppResources.SubTime_Sufficient,
            ETimeType.MaghribIshtibak => AppResources.SubTime_Ishtibak,
            ETimeType.IshaFirstThird => AppResources.TimeType_FirstThird,
            ETimeType.IshaMidnight => AppResources.TimeType_Midnight,
            ETimeType.IshaSecondThird => AppResources.TimeType_SecondThird,
            ETimeType.QiblaTime => AppResources.Prayer_Qibla,
            _ => timeType.ToString()
        };
    }
}
