using System.Text;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Semerkand.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Models;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Presentation.Localization;

namespace PrayerTimeEngine.Presentation.Services;

/// <summary>
/// The texts of the overview dialogs of the options menu. Built here from the profile data instead
/// of in the application layer, so they can use the translated texts of <see cref="AppResources"/>.
/// </summary>
public class ProfileOverviewTextService(
        IProfileService profileService,
        TimeTypeAttributeService timeTypeAttributeService,
        IAcarogluAccessService acarogluAccessService
    )
{
    public string GetTimeConfigurationText(DynamicProfile profile)
    {
        var text = new StringBuilder();

        foreach (KeyValuePair<ETimeSection, List<ETimeType>> sectionTimeTypes in timeTypeAttributeService.SectionToTimeTypes)
        {
            text.AppendLine(LocalizedNames.GetSectionName(sectionTimeTypes.Key));

            foreach (ETimeType timeType in sectionTimeTypes.Value)
            {
                if (!timeTypeAttributeService.ConfigurableTypes.Contains(timeType)
                    || !acarogluAccessService.IsAvailable(timeType, timeTypeAttributeService))
                {
                    continue;
                }

                // profiles which were saved before a time type was introduced have no config for it
                if (profileService.GetTimeConfig(profile, timeType) is not GenericSettingConfiguration config)
                {
                    continue;
                }

                text.Append("- ");
                text.Append(string.Format(AppResources.Overview_TimeConfigurationEntry, LocalizedNames.GetTimeTypeName(timeType), config.Source));

                if (config is MuwaqqitDegreeCalculationConfiguration degreeConfig)
                {
                    text.Append($" ({string.Format(AppResources.Overview_Degree, degreeConfig.Degree)})");
                }
                else if (config is WaqtiCalculationConfiguration waqtiConfig)
                {
                    text.Append(waqtiConfig.Degree is double waqtiDegree
                        ? $" ({string.Format(AppResources.Overview_Method, waqtiConfig.Method)}, {string.Format(AppResources.Overview_Degree, waqtiDegree)})"
                        : $" ({string.Format(AppResources.Overview_Method, waqtiConfig.Method)})");
                }
                else if (config is AcarogluCalculationConfiguration acarogluConfig)
                {
                    string details = GetAcarogluDetails(acarogluConfig);
                    if (details.Length > 0)
                    {
                        text.Append($" ({details})");
                    }
                }

                if (config.MinuteAdjustment != 0)
                {
                    text.Append($", {string.Format(AppResources.Overview_MinuteAdjustment, config.MinuteAdjustment)}");
                }

                text.AppendLine();
            }

            text.AppendLine();
        }

        return text.ToString().TrimEnd();
    }

    /// <summary>
    /// The few settings of an Acaroğlu time that belong into an overview: the twilight for the end
    /// of the evening and the beginning of the night prayer, the altitude for the time that has no
    /// phenomenon of the dissertation, and the time within the place. The version of the algorithm
    /// and the method for absent times are left to the settings page.
    /// </summary>
    private static string GetAcarogluDetails(AcarogluCalculationConfiguration configuration)
    {
        List<string> details = [];

        if (configuration.TimeType is ETimeType.MaghribEnd or ETimeType.IshaStart)
        {
            details.Add(LocalizedNames.GetTwilightName(configuration.Twilight));
        }
        else if (configuration.TimeType == ETimeType.FajrKaraha)
        {
            details.Add(string.Format(AppResources.Overview_Degree, configuration.Degree));
        }

        // the Qibla time is one time for the place
        if (configuration.TimeType != ETimeType.QiblaTime)
        {
            details.Add(LocalizedNames.GetExtremeTimeName(configuration.ExtremeTime));
        }

        return string.Join(", ", details);
    }

    public string GetLocationDataText(DynamicProfile profile)
    {
        var muwaqqitLocationData = profileService.GetLocationConfig(profile, EDynamicPrayerTimeProviderType.Muwaqqit) as MuwaqqitLocationData;
        var faziletLocationData = profileService.GetLocationConfig(profile, EDynamicPrayerTimeProviderType.Fazilet) as FaziletLocationData;
        var semerkandLocationData = profileService.GetLocationConfig(profile, EDynamicPrayerTimeProviderType.Semerkand) as SemerkandLocationData;
        var waqtiLocationData = profileService.GetLocationConfig(profile, EDynamicPrayerTimeProviderType.Waqti) as WaqtiLocationData;
        var acarogluLocationData = profileService.GetLocationConfig(profile, EDynamicPrayerTimeProviderType.Acaroglu) as AcarogluLocationData;

        string coordinates = muwaqqitLocationData is null
            ? AppResources.Overview_NotSet
            : $"{muwaqqitLocationData.Latitude} / {muwaqqitLocationData.Longitude}";

        string waqtiCoordinates = waqtiLocationData is null
            ? AppResources.Overview_NotSet
            : $"{waqtiLocationData.Latitude} / {waqtiLocationData.Longitude}";

        string acarogluLatitudes = acarogluLocationData is null
            ? AppResources.Overview_NotSet
            : $"{acarogluLocationData.SouthernmostLatitude:0.#####} – {acarogluLocationData.NorthernmostLatitude:0.#####}";

        string acarogluLongitudes = acarogluLocationData is null
            ? AppResources.Overview_NotSet
            : $"{acarogluLocationData.WesternmostLongitude:0.#####} – {acarogluLocationData.EasternmostLongitude:0.#####}";

        string acarogluElevations = acarogluLocationData is null || !acarogluLocationData.HasElevations
            ? AppResources.Overview_NotSet
            : string.Format(AppResources.Overview_ElevationsValue, acarogluLocationData.HighestElevation, acarogluLocationData.HorizonElevation);

        string text = $"""
            Muwaqqit
            - {AppResources.Overview_Coordinates}: {coordinates}
            - {AppResources.Overview_TimeZone}: {OrNotSet(muwaqqitLocationData?.TimezoneName)}

            Fazilet
            - {AppResources.Overview_Country}: {OrNotSet(faziletLocationData?.CountryName)}
            - {AppResources.Overview_City}: {OrNotSet(faziletLocationData?.CityName)}

            Semerkand
            - {AppResources.Overview_Country}: {OrNotSet(semerkandLocationData?.CountryName)}
            - {AppResources.Overview_City}: {OrNotSet(semerkandLocationData?.CityName)}

            Waqti
            - {AppResources.Overview_Coordinates}: {waqtiCoordinates}
            - {AppResources.Overview_TimeZone}: {OrNotSet(waqtiLocationData?.TimezoneName)}
            """;

        // a provider that is locked on this device is not mentioned
        if (!acarogluAccessService.IsUnlocked)
        {
            return text;
        }

        return text + Environment.NewLine + Environment.NewLine + $"""
            Acaroğlu
            - {AppResources.Overview_Latitudes}: {acarogluLatitudes}
            - {AppResources.Overview_Longitudes}: {acarogluLongitudes}
            - {AppResources.Overview_Elevations}: {acarogluElevations}
            - {AppResources.Overview_TimeZone}: {OrNotSet(acarogluLocationData?.TimezoneName)}
            """;
    }

    private static string OrNotSet(string? value)
        => string.IsNullOrWhiteSpace(value) ? AppResources.Overview_NotSet : value;
}
