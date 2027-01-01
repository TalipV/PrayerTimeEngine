using NodaTime;
using NodaTime.TimeZones;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;

/// <summary>
/// Prayer times calculated on the server itself after the dissertation of Harun Acaroğlu (see
/// <see cref="AcarogluCalculator"/>). No web service is involved in the calculation itself; only the
/// outline and the heights of the city are looked up once per place.
/// </summary>
/// <remarks>
/// The calculator knows the 17 solar phenomena of the dissertation's tables, its Qibla time and
/// one altitude of the user's choice. Which of them fills which time of the app is decided here,
/// for the beginning of the afternoon and of the night prayer depending on the shadow length and
/// the twilight of the configuration (docs/acaroglu/specification.md, section 8, and
/// decisions.md, D-009, D-014, D-031 and D-032).
/// </remarks>
public class AcarogluDynamicPrayerTimeProvider(
        IAcarogluGeometryService geometryService
    ) : IDynamicPrayerTimeProvider
{
    private static readonly AcarogluCalculationConfiguration s_defaultConfiguration = new() { TimeType = ETimeType.FajrStart };

    public Task<List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>> GetPrayerTimesAsync(
        ZonedDateTime date,
        BaseLocationData locationData,
        List<GenericSettingConfiguration> configurations,
        CancellationToken cancellationToken)
    {
        if (locationData is not AcarogluLocationData acarogluLocationData)
        {
            throw new Exception("Acaroglu specific location information was not provided!");
        }

        ArgumentNullException.ThrowIfNull(configurations);

        DateTimeZone zone = DateTimeZoneProviders.Tzdb[acarogluLocationData.TimezoneName];
        AcarogluCityGeometry geometry = acarogluLocationData.ToGeometry();
        var result = new List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>();

        // every combination of version, method and date is one calculation of a whole day
        var calculations = new Dictionary<(AcarogluCalculationSettings Settings, LocalDate Date), AcarogluDayTimes>();

        foreach (GenericSettingConfiguration configuration in configurations)
        {
            cancellationToken.ThrowIfCancellationRequested();

            AcarogluCalculationConfiguration acarogluConfiguration = configuration as AcarogluCalculationConfiguration ?? s_defaultConfiguration;

            if (GetPhenomenon(configuration.TimeType, acarogluConfiguration.Twilight) is not (EAcarogluTime phenomenon, bool isOfNextDay))
            {
                continue;
            }

            var settings = new AcarogluCalculationSettings(
                acarogluConfiguration.Version,
                acarogluConfiguration.HighLatitudeMethod,
                acarogluConfiguration.ReferencePlace,
                acarogluConfiguration.CustomReferenceLatitude,
                // only where it is needed, so that all other times share one calculation of the day
                MorningDegree: phenomenon == EAcarogluTime.MorningDegree ? acarogluConfiguration.Degree : null);
            LocalDate calculationDate = isOfNextDay ? date.Date.PlusDays(1) : date.Date;

            if (!calculations.TryGetValue((settings, calculationDate), out AcarogluDayTimes? times))
            {
                times = Calculate(calculationDate, zone, geometry, settings);
                calculations[(settings, calculationDate)] = times;
            }

            // a phenomenon that does not occur on that day is simply not returned
            if (times.GetTime(phenomenon, acarogluConfiguration.ExtremeTime) is AcarogluTimeResult time)
            {
                result.Add((configuration.TimeType, time.Instant.InZone(zone)));
            }
        }

        return Task.FromResult(result);
    }

    public HashSet<ETimeType> GetUnsupportedTimeTypes()
    {
        return [];
    }

    public async Task<BaseLocationData> GetLocationInfo(ProfilePlaceInfo place, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(place);

        AcarogluCityOutline outline = await geometryService.GetCityOutlineAsync(place, cancellationToken).ConfigureAwait(false);

        // heights that are listed for the city replace the ones the elevation service found
        AcarogluHeightCorrection? listedHeights = outline.HasOutline ? AcarogluHeightCorrections.Find(outline.Geometry) : null;

        return new AcarogluLocationData
        {
            SouthernmostLatitude = outline.Geometry.SouthernmostLatitude,
            NorthernmostLatitude = outline.Geometry.NorthernmostLatitude,
            WesternmostLongitude = outline.Geometry.WesternmostLongitude,
            EasternmostLongitude = outline.Geometry.EasternmostLongitude,
            HighestElevation = listedHeights?.HighestElevation ?? outline.Geometry.HighestElevation,
            HorizonElevation = listedHeights?.HorizonElevation ?? outline.Geometry.HorizonElevation,
            TimezoneName = place.TimezoneInfo.Name,
            HasOutline = outline.HasOutline,
            HasElevations = outline.HasElevations || listedHeights is not null,
            HasListedElevations = listedHeights is not null,
        };
    }

    /// <summary>
    /// The phenomenon of the calculator that fills a time of the app, and whether it is the one of
    /// the following day.
    /// </summary>
    /// <remarks>
    /// al-imsāk has no time of its own: it is the earliest break of dawn, which is the earliest
    /// extreme of <see cref="ETimeType.FajrStart"/> and what <see cref="ETimeType.IshaEnd"/> shows.
    /// al-ḍaḥwat al-kubrā has none either: it is the middle of the day from dawn to sunset, which
    /// the app derives itself as <see cref="ETimeType.DuhaHalfOfDay"/>.
    /// </remarks>
    public static (EAcarogluTime Phenomenon, bool IsOfNextDay)? GetPhenomenon(
        ETimeType timeType,
        EAcarogluTwilight twilight = EAcarogluTwilight.Ahmar)
    {
        // the twilight is a setting of its own
        EAcarogluTime ishaStart = twilight == EAcarogluTwilight.Abyad ? EAcarogluTime.IshaThani : EAcarogluTime.IshaAwwal;

        return timeType switch
        {
            ETimeType.FajrStart => (EAcarogluTime.Subh, false),
            ETimeType.FajrGhalas => (EAcarogluTime.Isfar, false),

            // no phenomenon of the dissertation: the altitude of the configuration (D-031)
            ETimeType.FajrKaraha => (EAcarogluTime.MorningDegree, false),
            ETimeType.FajrEnd => (EAcarogluTime.Shuruq, false),

            ETimeType.DuhaStart => (EAcarogluTime.Ishraq, false),

            ETimeType.DhuhrStart => (EAcarogluTime.Dhuhr, false),
            // always the shadow of once the length; twice the length is a time of its own (D-033)
            ETimeType.DhuhrEnd or ETimeType.AsrStart => (EAcarogluTime.AsrAwwal, false),

            ETimeType.AsrMithlayn => (EAcarogluTime.AsrThani, false),
            ETimeType.AsrKaraha => (EAcarogluTime.Isfirar, false),
            ETimeType.AsrEnd or ETimeType.MaghribStart => (EAcarogluTime.Maghrib, false),

            ETimeType.MaghribIshtibak => (EAcarogluTime.IshtibakNujum, false),
            ETimeType.MaghribEnd or ETimeType.IshaStart => (ishaStart, false),

            // the night prayer ends with the earliest break of dawn of the following day
            ETimeType.IshaEnd => (EAcarogluTime.Imsak, true),

            ETimeType.QiblaTime => (EAcarogluTime.Qibla, false),

            _ => null,
        };
    }

    private static AcarogluDayTimes Calculate(
        LocalDate date,
        DateTimeZone zone,
        AcarogluCityGeometry geometry,
        AcarogluCalculationSettings settings)
    {
        // the offsets that are valid at noon of the date, so that a change of the clock in the
        // night does not split the day
        ZoneInterval interval = zone.GetZoneInterval(date.At(new LocalTime(12, 0)).InZoneLeniently(zone).ToInstant());
        return AcarogluCalculator.CalculateBothExtremes(date, interval.WallOffset, interval.StandardOffset, geometry, settings);
    }
}
