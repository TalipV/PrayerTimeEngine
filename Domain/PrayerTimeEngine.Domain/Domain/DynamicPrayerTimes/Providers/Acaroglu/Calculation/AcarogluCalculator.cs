using NodaTime;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;

/// <summary>
/// Prayer times after Harun Acaroğlu, "The Calculation of Islamic Prayer Times According to the Four
/// Sunnī Schools" (dissertation, Humboldt-Universität zu Berlin, 2024), calculated locally.
/// </summary>
/// <remarks>
/// <para>
/// The algorithm, every formula with its equation number and every place where the tables of the
/// dissertation differ from its text are documented in docs/acaroglu (specification.md,
/// findings.md, decisions.md). "F-01" etc. below refer to findings.md.
/// </para>
/// <para>
/// Not covered yet: the zone of very high latitudes (section 6.1.3), i.e. days on which the sun does
/// not set or does not rise, and artificial times for anything but al-ʿishāʾ. On such days the
/// affected times are missing from the result.
/// </para>
/// <para>
/// The dissertation calculates one extreme time per phenomenon (Table 4.2): the latest or the
/// earliest time at which it occurs within the place. <see cref="CalculateBothExtremes"/> also gives
/// the other extreme. Only a part of that is the dissertation's own algorithm, the rest is derived
/// from its rules by us; docs/acaroglu/opposite-extremes.md says for every time which part is which.
/// </para>
/// </remarks>
public static class AcarogluCalculator
{
    private const double RadiansPerDegree = Math.PI / 180.0;
    private const double DegreesPerRadian = 180.0 / Math.PI;
    private const double Arcminute = 1.0 / 60.0;
    private const double Arcsecond = 1.0 / 3600.0;

    /// <summary>Equatorial radius of the earth in km (Eq. 4.53).</summary>
    private const double EquatorialRadius = 6378.137;

    /// <summary>Polar radius of the earth in km (Eq. 4.54).</summary>
    private const double PolarRadius = 6356.752;

    /// <summary>Equatorial horizontal parallax of the sun at 1 AU in degrees (Eq. 4.49, 6.42).</summary>
    private const double SolarParallax = 8.794 * Arcsecond;

    /// <summary>Largest radius of the solar disk in degrees (Eq. 4.61).</summary>
    private const double LargestSolarRadius = 976.42 * Arcsecond;

    /// <summary>Smallest radius of the solar disk in degrees (Eq. 5.17).</summary>
    private const double SmallestSolarRadius = 959.63 * Arcsecond / 1.01675;

    /// <summary>Refraction used below an apparent altitude of 5 degrees (Eq. 4.73).</summary>
    private const double HorizonRefraction = 1.0;

    /// <summary>
    /// Smallest refraction at sunset and sunrise (Eq. 6.30). The dissertation uses it for the limit
    /// of a latitude zone; here it gives the earliest possible sunset.
    /// </summary>
    private const double SmallestHorizonRefraction = 0.234;

    private const double DawnAltitude = -19.0;
    private const double MorningPrayerAltitude = -18.0;
    private const double RedTwilightAltitude = -17.0;
    private const double WhiteTwilightAltitude = -19.0;
    private const double BrightnessAltitude = -10.0;
    private const double SpearAltitude = 5.0;

    /// <summary>Latitude of the Kaaba in degrees (Eq. 5.19).</summary>
    private const double KaabaLatitude = 21.0 + (25.0 / 60.0) + (21.0 / 3600.0);

    /// <summary>Longitude of the Kaaba in degrees (Eq. 5.19).</summary>
    private const double KaabaLongitude = 39.0 + (49.0 / 60.0) + (34.3 / 3600.0);

    /// <summary>Above this lowest altitude of the night the red twilight counts as persisting (Eq. 6.22).</summary>
    private const double RedTwilightLimit = -16.5;

    /// <summary>al-ṣubḥ is at most this many minutes after al-imsāk (Eq. 6.15).</summary>
    private const int LargestDawnGapMinutes = 20;

    /// <summary>Two consecutive times are at least this many minutes apart (section 6.1.1).</summary>
    private const int SmallestGapMinutes = 5;

    /// <summary>
    /// A reference latitude that is derived from the lowest altitude of a night lies this many degrees
    /// (about 2 km) on the safe side, so that the twilight does disappear there.
    /// </summary>
    private const double ReferenceLatitudeMargin = 0.02;

    // which corrections lead from the apparent to the geometric altitude (Table 6.1)
    private static readonly Corrections s_horizonCorrections = new(Height: true, Dip: true, Parallax: true, Refraction: false, Radius: true);
    private static readonly Corrections s_sunsetCorrections = new(Height: true, Dip: true, Parallax: true, Refraction: true, Radius: true);
    private static readonly Corrections s_sunriseCorrections = new(Height: false, Dip: false, Parallax: true, Refraction: true, Radius: true);
    private static readonly Corrections s_morningPrayerCorrections = new(Height: false, Dip: false, Parallax: true, Refraction: false, Radius: false);
    private static readonly Corrections s_brightnessCorrections = new(Height: false, Dip: false, Parallax: false, Refraction: false, Radius: true);
    private static readonly Corrections s_afternoonCorrections = new(Height: false, Dip: false, Parallax: true, Refraction: true, Radius: false);

    // Not from the dissertation, which does not know this time: the corrections of al-isfār, the
    // phenomenon of Table 6.1 that is nearest to it (docs/acaroglu/decisions.md, D-031).
    private static readonly Corrections s_morningDegreeCorrections = s_brightnessCorrections;

    // Corrections of the other extreme where they differ from Table 6.1; not from the dissertation
    // (docs/acaroglu/opposite-extremes.md). The earliest sunrise is the one of the highest observer,
    // the earliest sunset and the earliest end of a twilight the one of the lowest observer.
    private static readonly Corrections s_earliestSunriseCorrections = s_sunsetCorrections;
    private static readonly Corrections s_earliestSunsetCorrections = s_sunriseCorrections with { UsesSmallestValues = true };
    private static readonly Corrections s_earliestTwilightEndCorrections = new(Height: false, Dip: false, Parallax: true, Refraction: false, Radius: true, UsesSmallestValues: true);

    /// <summary>
    /// Calculates all times of one civil date.
    /// </summary>
    /// <param name="date">The civil date at the place.</param>
    /// <param name="utcOffset">UTC offset that is valid at the place on that date, including daylight saving time.</param>
    /// <param name="standardOffset">UTC offset of the standard time of the place.</param>
    /// <param name="geometry">Outermost coordinates and heights of the place.</param>
    /// <param name="settings">Version of the algorithm and method for artificial times.</param>
    /// <returns>
    /// The times that could be calculated. A time is missing if its phenomenon does not occur and no
    /// artificial time is defined for it.
    /// </returns>
    public static IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> Calculate(
        LocalDate date,
        Offset utcOffset,
        Offset standardOffset,
        AcarogluCityGeometry geometry,
        AcarogluCalculationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(settings);

        var calculation = new Calculation(date, utcOffset, standardOffset, geometry, settings);
        return calculation.Run();
    }

    /// <summary>
    /// Like <see cref="Calculate"/>, but also gives the other extreme time of every phenomenon: the
    /// earliest time where the dissertation calculates the latest one, and the other way round.
    /// </summary>
    /// <remarks>
    /// The other extremes are not checked against any table, because the dissertation prints only
    /// one extreme. docs/acaroglu/opposite-extremes.md lists for every time what is taken from the
    /// dissertation and what is derived by us. A time has no other extreme when one of the rules for
    /// high latitudes (section 6.1) decided its time, and when it is artificial.
    /// </remarks>
    public static AcarogluDayTimes CalculateBothExtremes(
        LocalDate date,
        Offset utcOffset,
        Offset standardOffset,
        AcarogluCityGeometry geometry,
        AcarogluCalculationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(settings);

        var calculation = new Calculation(date, utcOffset, standardOffset, geometry, settings);
        Dictionary<EAcarogluTime, AcarogluTimeResult> times = calculation.Run();
        return new AcarogluDayTimes(times, calculation.OppositeExtremes);
    }

    /// <summary>
    /// Like <see cref="Calculate"/>, but also returns the unrounded times and the intermediate values of
    /// the regularly calculated phenomena, so that tests can compare them with the dissertation.
    /// </summary>
    internal static (IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> Times, IReadOnlyDictionary<EAcarogluTime, AcarogluTimeDetail> Details) CalculateWithDetails(
        LocalDate date,
        Offset utcOffset,
        Offset standardOffset,
        AcarogluCityGeometry geometry,
        AcarogluCalculationSettings settings)
    {
        var calculation = new Calculation(date, utcOffset, standardOffset, geometry, settings);
        Dictionary<EAcarogluTime, AcarogluTimeResult> times = calculation.Run();
        return (times, calculation.Details);
    }

    /// <summary>
    /// The direction of the Kaaba at a point, in degrees from north over east (Eq. 5.18 to 5.20).
    /// </summary>
    /// <remarks>
    /// Eq. 5.20 is printed as 180° plus an arctangent. That is the direction only where the
    /// denominator of its fraction is negative, which holds e.g. for all of Europe; the arctangent
    /// of two arguments used here gives the same value there and the right one everywhere else
    /// (docs/acaroglu/findings.md, F-13).
    /// </remarks>
    internal static double GetQiblaAzimuth(double latitude, double longitude)
    {
        double latitudeRadians = latitude * RadiansPerDegree;
        double longitudeDifference = (KaabaLongitude - longitude) * RadiansPerDegree;

        double denominator = (Math.Tan(KaabaLatitude * RadiansPerDegree) * Math.Cos(latitudeRadians))
            - (Math.Sin(latitudeRadians) * Math.Cos(longitudeDifference));

        double azimuth = Math.Atan2(Math.Sin(longitudeDifference), denominator) * DegreesPerRadian;
        return azimuth < 0.0 ? azimuth + 360.0 : azimuth;
    }

    /// <param name="UsesSmallestValues">
    /// The smallest radius of the solar disk and the smallest refraction near the horizon instead of
    /// the largest ones. Only for the other extreme.
    /// </param>
    private readonly record struct Corrections(bool Height, bool Dip, bool Parallax, bool Refraction, bool Radius, bool UsesSmallestValues = false);

    /// <summary>State of the calculation of one date.</summary>
    private sealed class Calculation
    {
        private readonly LocalDate _date;
        private readonly Offset _utcOffset;
        private readonly double _utcOffsetHours;
        private readonly double _standardOffsetHours;
        private readonly AcarogluCityGeometry _geometry;
        private readonly AcarogluCalculationSettings _settings;
        private readonly SolarDay _day;
        private readonly SolarDay _nextDay;
        private readonly double _heightCorrection;
        private readonly double _dipRefraction;
        private readonly Dictionary<EAcarogluTime, AcarogluTimeResult> _result = [];

        /// <summary>Unrounded times in hours of the date and how they were found.</summary>
        internal Dictionary<EAcarogluTime, AcarogluTimeDetail> Details { get; } = [];

        /// <summary>The other extreme time of the phenomena, as far as there is one.</summary>
        internal Dictionary<EAcarogluTime, AcarogluTimeResult> OppositeExtremes { get; } = [];

        internal Calculation(LocalDate date, Offset utcOffset, Offset standardOffset, AcarogluCityGeometry geometry, AcarogluCalculationSettings settings)
        {
            _date = date;
            _utcOffset = utcOffset;
            _utcOffsetHours = utcOffset.Seconds / 3600.0;
            _standardOffsetHours = standardOffset.Seconds / 3600.0;
            _geometry = geometry;
            _settings = settings;
            _day = CreateDay(date);
            _nextDay = CreateDay(date.PlusDays(1));

            // Eq. 4.75 and 4.76
            double rootOfLocalHeight = Math.Sqrt(geometry.LocalHeight);
            _heightCorrection = 1.93 * Arcminute * rootOfLocalHeight;
            _dipRefraction = 0.17 * Arcminute * rootOfLocalHeight;
        }

        internal Dictionary<EAcarogluTime, AcarogluTimeResult> Run()
        {
            double imsak = GetImsak(_day);
            int imsakMinute = RoundDown(imsak);
            Record(EAcarogluTime.Imsak, imsak);
            Add(EAcarogluTime.Imsak, imsakMinute);

            double subh = GetSubh(_day, imsakMinute);
            Record(EAcarogluTime.Subh, subh);
            Add(EAcarogluTime.Subh, RoundUp(subh));

            // al-imsāk is the earliest and al-ṣubḥ the latest break of dawn (section 5.3, PDF 235),
            // so each of them is the other extreme of the other one
            AddOpposite(EAcarogluTime.Imsak, RoundUp(subh));
            AddOpposite(EAcarogluTime.Subh, imsakMinute);

            AddAltitudeTime(EAcarogluTime.Isfar, BrightnessAltitude, s_brightnessCorrections, isAfterTransit: false, isLatest: true);

            // an altitude of the user's choice, not a phenomenon of the dissertation (D-031)
            if (_settings.MorningDegree is double morningDegree)
            {
                AddAltitudeTime(EAcarogluTime.MorningDegree, morningDegree, s_morningDegreeCorrections, isAfterTransit: false, isLatest: true);
            }
            AddAltitudeTime(EAcarogluTime.Ishraq, SpearAltitude, s_sunriseCorrections, isAfterTransit: false, isLatest: true);
            AddAltitudeTime(EAcarogluTime.Isfirar, SpearAltitude, s_sunriseCorrections, isAfterTransit: true, isLatest: false);
            AddAltitudeTime(EAcarogluTime.IshtibakNujum, BrightnessAltitude, s_brightnessCorrections, isAfterTransit: true, isLatest: false);

            // al-shurūq is the latest sunrise within the place, but as the end of a prayer time its
            // minute is cut off instead of rounded up (F-02)
            if (GetSunrise(_day) is double sunrise)
            {
                Record(EAcarogluTime.Shuruq, sunrise);
                Add(EAcarogluTime.Shuruq, RoundDown(sunrise));

                // the earliest sunrise: the dissertation leaves out the height of the observer only
                // because it wants the latest one (PDF 246)
                AddOpposite(EAcarogluTime.Shuruq, GetAltitudeTime(_day, 0.0, s_earliestSunriseCorrections, isAfterTransit: false, isLatest: false), isLatest: false);
            }

            double istiwa = GetMeridianPassageLimit(isAfterTransit: false);
            Record(EAcarogluTime.Istiwa, istiwa);
            Add(EAcarogluTime.Istiwa, RoundDown(istiwa));
            AddOpposite(EAcarogluTime.Istiwa, GetOppositeMeridianPassageLimit(isAfterTransit: false), isLatest: true);

            double dhuhr = GetMeridianPassageLimit(isAfterTransit: true);
            Record(EAcarogluTime.Dhuhr, dhuhr);
            Add(EAcarogluTime.Dhuhr, RoundUp(dhuhr));
            AddOpposite(EAcarogluTime.Dhuhr, GetOppositeMeridianPassageLimit(isAfterTransit: true), isLatest: false);

            if (GetAsr(shadowFactor: 1.0, isLatest: true) is double firstAsr)
            {
                Record(EAcarogluTime.AsrAwwal, firstAsr);
                Add(EAcarogluTime.AsrAwwal, RoundUp(firstAsr));
                AddOpposite(EAcarogluTime.AsrAwwal, GetAsr(shadowFactor: 1.0, isLatest: false), isLatest: false);
            }

            if (GetAsr(shadowFactor: 2.0, isLatest: true) is double secondAsr)
            {
                Record(EAcarogluTime.AsrThani, secondAsr);
                Add(EAcarogluTime.AsrThani, RoundUp(secondAsr));
                AddOpposite(EAcarogluTime.AsrThani, GetAsr(shadowFactor: 2.0, isLatest: false), isLatest: false);
            }

            AddQibla();

            if (GetSunset(_day) is not double sunset)
            {
                // the sun does not set: very high latitudes, not covered yet
                return _result;
            }

            Record(EAcarogluTime.Maghrib, sunset);
            Add(EAcarogluTime.Maghrib, RoundUp(sunset));
            AddOpposite(EAcarogluTime.Maghrib, GetAltitudeTime(_day, 0.0, s_earliestSunsetCorrections, isAfterTransit: true, isLatest: false), isLatest: false);

            // derived times use the unrounded times (F-06, Eq. 6.52 to 6.54)
            double nextImsak = 24.0 + GetImsak(_nextDay);
            int nextImsakMinute = RoundDown(nextImsak);
            AddDerived(EAcarogluTime.DahwaKubra, imsak + ((sunset - imsak) / 2.0));
            AddDerived(EAcarogluTime.ThuluthLayl, sunset + ((nextImsak - sunset) / 3.0));
            AddDerived(EAcarogluTime.NisfLayl, sunset + ((nextImsak - sunset) / 2.0));

            // The other extreme of the derived times is the latest one: the same formulas with the
            // latest break of dawn (al-ṣubḥ) in place of the earliest one (al-imsāk).
            double nextSubh = 24.0 + GetSubh(_nextDay, nextImsakMinute - (24 * 60));
            AddOpposite(EAcarogluTime.DahwaKubra, subh + ((sunset - subh) / 2.0), isLatest: true);
            AddOpposite(EAcarogluTime.ThuluthLayl, sunset + ((nextSubh - sunset) / 3.0), isLatest: true);
            AddOpposite(EAcarogluTime.NisfLayl, sunset + ((nextSubh - sunset) / 2.0), isLatest: true);

            AddIsha(EAcarogluTime.IshaAwwal, RedTwilightAltitude, sunset, nextImsakMinute);
            AddIsha(EAcarogluTime.IshaThani, WhiteTwilightAltitude, sunset, nextImsakMinute);

            return _result;
        }

        private SolarDay CreateDay(LocalDate date, bool invertSeasons = false, double? latitudeOverride = null)
        {
            return new SolarDay(date, _utcOffsetHours, _standardOffsetHours, _geometry, _settings.Version, invertSeasons, latitudeOverride);
        }

        #region al-imsāk and al-ṣubḥ

        /// <summary>
        /// al-imsāk with the gradual reduction of the tamkīn corrections near the latitude at which
        /// dawn no longer breaks (Eq. 6.2 to 6.7 and 6.10 to 6.13).
        /// </summary>
        private double GetImsak(SolarDay day)
        {
            // the lowest altitude is taken at the coordinates al-imsāk itself uses (F-04)
            double lowestAltitude = day.GetMinimumAltitude(day.NorthernLatitude, day.EasternLongitude);
            double midnight = day.GetLowerTransit(day.EasternLongitude);

            if (GetReducedTwilightAltitude(day, DawnAltitude, lowestAltitude, allowsModerateZone: true) is not double altitude)
            {
                // dawn does not break: astronomical midnight at the easternmost border (Eq. 6.7, 6.13)
                return midnight;
            }

            return day.GetTimeOfAltitude(altitude, isAfterTransit: false, isLatest: false, startsAtLowerTransit: true) ?? midnight;
        }

        /// <summary>
        /// Geometric altitude of a twilight phenomenon whose apparent altitude is given, with the sum
        /// γ of its tamkīn corrections reduced gradually while the lowest altitude of the night comes
        /// close to it.
        /// </summary>
        /// <returns>The altitude, or null if the lowest altitude of the night stays above the apparent one.</returns>
        private double? GetReducedTwilightAltitude(SolarDay day, double apparentAltitude, double lowestAltitude, bool allowsModerateZone)
        {
            if (lowestAltitude > apparentAltitude)
            {
                return null;
            }

            double regularAltitude = GetGeometricAltitude(day, apparentAltitude, s_horizonCorrections);

            // In the zone of moderate latitudes the reduction ends at the lowest altitude of the
            // night of the summer solstice (Eq. 6.3 to 6.6), above it at the apparent altitude itself
            // (Eq. 6.10 and 6.11). Both are one rule with this reference altitude.
            double referenceAltitude = apparentAltitude;

            if (allowsModerateZone)
            {
                double lowestAltitudeOfSolstice = -90.0 + day.NorthernLatitude + day.GetPosition(0.0).Obliquity;
                referenceAltitude = Math.Min(apparentAltitude, lowestAltitudeOfSolstice);
            }

            return lowestAltitude > (2.0 * regularAltitude) - referenceAltitude
                ? (referenceAltitude + lowestAltitude) / 2.0
                : regularAltitude;
        }

        /// <summary>al-ṣubḥ (Eq. 6.14 to 6.17 with the altitude of Table 6.1, F-05).</summary>
        /// <param name="day">The date.</param>
        /// <param name="imsakMinute">The rounded al-imsāk of that date in minutes since its 00:00.</param>
        private double GetSubh(SolarDay day, int imsakMinute)
        {
            double altitude = GetGeometricAltitude(day, MorningPrayerAltitude, s_morningPrayerCorrections);
            double lowestAltitude = day.GetMinimumAltitude(day.SouthernLatitude, day.WesternLongitude);

            // at most 20 minutes after the rounded al-imsāk (Eq. 6.15)
            double latest = (imsakMinute + LargestDawnGapMinutes) / 60.0;

            if (lowestAltitude < altitude - Arcminute
                && day.GetTimeOfAltitude(altitude, isAfterTransit: false, isLatest: true, startsAtLowerTransit: true) is double regular)
            {
                return Math.Min(regular, latest);
            }

            // the sun does not sink that far: end of its perceptible lower meridian passage (Eq. 6.17)
            double? endOfLowerPassage = day.GetTimeOfAltitude(
                lowestAltitude + Arcminute,
                isAfterTransit: false,
                isLatest: true,
                latitude: day.SouthernLatitude,
                treatsMissingAsLowerTransit: true);

            return Math.Min(endOfLowerPassage ?? latest, latest);
        }

        #endregion al-imsāk and al-ṣubḥ

        #region Daytime

        private double? GetSunrise(SolarDay day)
        {
            return GetAltitudeTime(day, 0.0, s_sunriseCorrections, isAfterTransit: false, isLatest: true);
        }

        private double? GetSunset(SolarDay day)
        {
            return GetAltitudeTime(day, 0.0, s_sunsetCorrections, isAfterTransit: true, isLatest: true);
        }

        /// <summary>
        /// al-istiwāʾ or al-ẓuhr: the sun is one arcminute below its highest altitude (Eq. 5.4 to 5.7).
        /// The dissertation's tables use the latitude closer to the equator (F-03).
        /// </summary>
        private double GetMeridianPassageLimit(bool isAfterTransit)
        {
            double longitude = isAfterTransit ? _day.WesternLongitude : _day.EasternLongitude;
            double latitude = _day.SouthernLatitude;
            double altitude = _day.GetMaximumAltitude(latitude, longitude) - Arcminute;

            return _day.GetTimeOfAltitude(altitude, isAfterTransit, isLatest: isAfterTransit, latitude: latitude)
                ?? _day.GetTransit(longitude);
        }

        /// <summary>
        /// The other extreme of al-istiwāʾ (its latest time) or of al-ẓuhr (its earliest time): the
        /// sun is one arcminute below its highest altitude for the first observer within the place
        /// instead of for the last one. Not from the dissertation, see docs/acaroglu/opposite-extremes.md.
        /// </summary>
        private double GetOppositeMeridianPassageLimit(bool isAfterTransit)
        {
            // the latest beginning belongs to the westernmost longitude, the earliest end to the easternmost one
            bool isLatest = !isAfterTransit;
            double longitude = isLatest ? _day.WesternLongitude : _day.EasternLongitude;
            double transit = _day.GetTransit(longitude);
            double? closest = null;

            // the latitude at which the passage is shorter, each with its own highest altitude
            foreach (double latitude in (double[])[_day.SouthernLatitude, _day.NorthernLatitude])
            {
                double altitude = _day.GetMaximumAltitude(latitude, longitude) - Arcminute;

                if (_day.GetTimeOfAltitude(altitude, isAfterTransit, isLatest, latitude: latitude) is double found
                    && (closest is not double current || Math.Abs(found - transit) < Math.Abs(current - transit)))
                {
                    closest = found;
                }
            }

            return closest ?? transit;
        }

        /// <summary>al-ʿaṣr: shadows have grown by a multiple of the length of their object (Eq. 5.89, 5.90).</summary>
        /// <param name="shadowFactor">1 for al-ʿaṣr al-awwal, 2 for al-ʿaṣr al-thānī.</param>
        /// <param name="isLatest">
        /// The latest time as in the dissertation. Otherwise the earliest one: Eq. 5.15 and 5.16 with
        /// every choice of Eq. 5.89 and 5.90 the other way round, which is not from the dissertation.
        /// </param>
        private double? GetAsr(double shadowFactor, bool isLatest)
        {
            double westernDeclination = _day.GetDeclination(_day.GetTransit(_day.WesternLongitude));
            double easternDeclination = _day.GetDeclination(_day.GetTransit(_day.EasternLongitude));

            // The lowest altitude gives the latest time. The altitude falls with the argument of the
            // tangent, so the latest time takes the northernmost latitude, the smaller declination at
            // transit and the smallest radius there, and subtracts the largest radius (section 5.1).
            double latitude = isLatest ? _day.NorthernLatitude : _day.SouthernLatitude;
            double declinationAtTransit = isLatest
                ? Math.Min(westernDeclination, easternDeclination)
                : Math.Max(westernDeclination, easternDeclination);
            double radiusAtTransit = isLatest ? SmallestSolarRadius : LargestSolarRadius;
            double radiusOfLimb = isLatest ? LargestSolarRadius : SmallestSolarRadius;

            double shadowAtTransit = Math.Tan((latitude - declinationAtTransit - radiusAtTransit) * RadiansPerDegree);
            double apparentAltitude = (Math.Atan(1.0 / (shadowFactor + shadowAtTransit)) * DegreesPerRadian) - radiusOfLimb;

            return GetAltitudeTime(_day, apparentAltitude, s_afternoonCorrections, isAfterTransit: true, isLatest);
        }

        #endregion Daytime

        #region al-ʿishāʾ

        private void AddIsha(EAcarogluTime time, double apparentAltitude, double sunset, int nextImsakMinute)
        {
            if (GetRegularIsha(apparentAltitude, out bool usesZoneRule) is double regular)
            {
                Record(time, regular);
                int minute = RoundUp(regular);

                // The earliest end of the twilight, for the lowest observer. Only where no rule for
                // high latitudes decides the time: those rules are written for the latest time.
                if (!usesZoneRule && minute <= nextImsakMinute - SmallestGapMinutes)
                {
                    AddOpposite(time, GetAltitudeTime(_day, apparentAltitude, s_earliestTwilightEndCorrections, isAfterTransit: true, isLatest: false), isLatest: false);
                }

                // at least five minutes before the next al-imsāk (section 6.1.1, F-06)
                if (minute > nextImsakMinute - SmallestGapMinutes)
                {
                    minute = nextImsakMinute - SmallestGapMinutes;

                    if (time == EAcarogluTime.IshaThani && !HasWhiteTwilightDisappeared(minute / 60.0))
                    {
                        AddArtificialIsha(time, apparentAltitude, sunset, nextImsakMinute);
                        return;
                    }
                }

                Add(time, minute);
                return;
            }

            AddArtificialIsha(time, apparentAltitude, sunset, nextImsakMinute);
        }

        /// <summary>
        /// Time of the disappearance of the red (Eq. 6.18 to 6.22) or the white twilight (Eq. 6.8,
        /// 6.10 to 6.12), or null if it persists through the night.
        /// </summary>
        /// <param name="apparentAltitude">Apparent altitude of the end of the twilight.</param>
        /// <param name="usesZoneRule">A rule for high latitudes changed the altitude of the phenomenon.</param>
        private double? GetRegularIsha(double apparentAltitude, out bool usesZoneRule)
        {
            // lowest altitude of the following night at the coordinates al-ʿishāʾ itself uses (F-04)
            double lowestAltitude = _nextDay.GetMinimumAltitude(_nextDay.NorthernLatitude, _nextDay.EasternLongitude);
            double? altitude;
            usesZoneRule = true;

            if (apparentAltitude == RedTwilightAltitude)
            {
                if (lowestAltitude > RedTwilightLimit)
                {
                    return null;
                }

                altitude = lowestAltitude >= RedTwilightAltitude
                    ? lowestAltitude + Arcminute
                    : GetReducedTwilightAltitude(_day, apparentAltitude, lowestAltitude, allowsModerateZone: false);
            }
            else
            {
                altitude = GetReducedTwilightAltitude(_day, apparentAltitude, lowestAltitude, allowsModerateZone: true);
            }

            if (altitude is not double found)
            {
                return null;
            }

            usesZoneRule = found != GetGeometricAltitude(_day, apparentAltitude, s_horizonCorrections);
            return _day.GetTimeOfAltitude(found, isAfterTransit: true, isLatest: true);
        }

        /// <summary>
        /// Whether the sun is at least 19 degrees below the horizon somewhere within the place
        /// (section 6.1.1).
        /// </summary>
        private bool HasWhiteTwilightDisappeared(double time)
        {
            return _day.GetAltitude(time, _day.SouthernLatitude, _day.EasternLongitude) <= WhiteTwilightAltitude
                || _day.GetAltitude(time, _day.SouthernLatitude, _day.WesternLongitude) <= WhiteTwilightAltitude;
        }

        /// <summary>
        /// Artificial al-ʿishāʾ: the time span from al-maghrib to al-ʿishāʾ is taken from a reference,
        /// either as it is (aqrab al-bilād) or in proportion to the length of the night from
        /// al-maghrib to the next al-shurūq (Eq. 6.24 and 6.29).
        /// </summary>
        private void AddArtificialIsha(EAcarogluTime time, double apparentAltitude, double sunset, int nextImsakMinute)
        {
            SolarDay referenceDay;
            SolarDay referenceNextDay;

            if (_settings.HighLatitudeMethod == EAcarogluHighLatitudeMethod.InikasAlFusul)
            {
                referenceDay = CreateDay(_date, invertSeasons: true);
                referenceNextDay = CreateDay(_date.PlusDays(1), invertSeasons: true);
            }
            else
            {
                double referenceLatitude = GetReferenceLatitude(apparentAltitude);
                referenceDay = CreateDay(_date, latitudeOverride: referenceLatitude);
                referenceNextDay = CreateDay(_date.PlusDays(1), latitudeOverride: referenceLatitude);
            }

            if (GetSunrise(_nextDay) is not double nextSunrise
                || GetSunset(referenceDay) is not double referenceSunset
                || GetSunrise(referenceNextDay) is not double referenceNextSunrise
                || GetAltitudeTime(referenceDay, apparentAltitude, s_horizonCorrections, isAfterTransit: true, isLatest: true) is not double referenceIsha)
            {
                return;
            }

            double referenceSpan = referenceIsha - referenceSunset;

            if (_settings.HighLatitudeMethod is EAcarogluHighLatitudeMethod.AqrabAlBilad or EAcarogluHighLatitudeMethod.AqrabAlBiladAlways)
            {
                // the bare time span: always, or as long as it ends early enough before the next break of dawn
                int minute = RoundUp(sunset + referenceSpan);

                if (_settings.HighLatitudeMethod == EAcarogluHighLatitudeMethod.AqrabAlBiladAlways
                    || minute <= nextImsakMinute - SmallestGapMinutes)
                {
                    Add(time, minute, isArtificial: true);
                    return;
                }
            }

            double nightRatio = (24.0 + nextSunrise - sunset) / (24.0 + referenceNextSunrise - referenceSunset);
            Add(time, RoundUp(sunset + (referenceSpan * nightRatio)), isArtificial: true);
        }

        /// <summary>
        /// The latitude of the reference place of the aqrab al-bilād methods, as a northern latitude.
        /// </summary>
        private double GetReferenceLatitude(double apparentAltitude)
        {
            // the lowest altitude of the night at a latitude is -90° + latitude + declination; the
            // twilight disappears where that is not above the geometric altitude of the phenomenon
            double geometricAltitude = GetGeometricAltitude(_day, apparentAltitude, s_horizonCorrections);

            switch (_settings.ReferencePlace)
            {
                case EAcarogluReferencePlace.TwilightDisappearsAllYear:
                    // the night of the summer solstice decides, in which the declination is the obliquity
                    return 90.0 + geometricAltitude - _day.GetPosition(12.0).Obliquity - ReferenceLatitudeMargin;

                case EAcarogluReferencePlace.TwilightDisappearsThatNight:
                    // the declination changes during the night; the larger one decides
                    double declination = Math.Max(
                        _day.GetDeclination(_day.GetTransit(_day.WesternLongitude)),
                        _nextDay.GetDeclination(_nextDay.GetLowerTransit(_nextDay.WesternLongitude)));
                    return 90.0 + geometricAltitude - declination - ReferenceLatitudeMargin;

                case EAcarogluReferencePlace.CustomLatitude when _settings.CustomReferenceLatitude is double customLatitude:
                    return Math.Abs(customLatitude);

                default:
                    // the nearest latitude at which the twilight still disappears early enough before
                    // the end of the first third of the night (section 6.1.2 and the author's corrections)
                    bool isRedTwilight = apparentAltitude == RedTwilightAltitude;

                    return _settings.Version == EAcarogluAlgorithmVersion.Dissertation
                        ? (isRedTwilight ? 45.0 : 42.5)
                        : (isRedTwilight ? 40.0 + (8.0 / 60.0) + (22.42 / 3600.0) : 37.0 + (48.0 / 60.0) + (24.52 / 3600.0));
            }
        }

        #endregion al-ʿishāʾ

        #region Qibla time

        /// <summary>
        /// The Qibla time (PDF 190-191): the time at which the sun stands in the direction of the
        /// Kaaba, for the centre of the place.
        /// </summary>
        /// <remarks>
        /// Ours, not the dissertation's: the centre is the middle of the outermost coordinates
        /// instead of the centre of the polygon, which is not stored; the time is rounded to the
        /// nearest minute, because it is a moment and neither a beginning nor an end; and where
        /// the sun is not above the horizon in that direction there is no time, instead of the
        /// time of a direction that is turned by a multiple of 90° (D-032).
        /// </remarks>
        private void AddQibla()
        {
            double latitude = (_geometry.SouthernmostLatitude + _geometry.NorthernmostLatitude) / 2.0;
            double longitude = (_geometry.WesternmostLongitude + _geometry.EasternmostLongitude) / 2.0;
            double azimuth = GetQiblaAzimuth(latitude, longitude);

            // a southern place is calculated as its mirror image north of the equator, in which
            // north and south are exchanged
            bool isSouthern = latitude < 0.0;
            double usedAzimuth = isSouthern ? (540.0 - azimuth) % 360.0 : azimuth;

            if (_day.GetTimeOfAzimuth(usedAzimuth, Math.Abs(latitude), longitude) is (double time, double altitude)
                && altitude > 0.0)
            {
                Add(EAcarogluTime.Qibla, (int)Math.Round(time * 60.0));
            }
        }

        #endregion Qibla time

        #region Altitudes and corrections

        private void AddAltitudeTime(EAcarogluTime time, double apparentAltitude, Corrections corrections, bool isAfterTransit, bool isLatest)
        {
            if (GetAltitudeTime(_day, apparentAltitude, corrections, isAfterTransit, isLatest) is double found)
            {
                Record(time, found);
                Add(time, isLatest ? RoundUp(found) : RoundDown(found));

                // the other extreme of the same altitude: the other outermost coordinates and the
                // other rounding, both as in the dissertation (sections 4.2.1.1 and 4.2.2)
                AddOpposite(time, GetAltitudeTime(_day, apparentAltitude, corrections, isAfterTransit, !isLatest), isLatest: !isLatest);
            }
        }

        private double? GetAltitudeTime(SolarDay day, double apparentAltitude, Corrections corrections, bool isAfterTransit, bool isLatest)
        {
            return day.GetTimeOfAltitude(GetGeometricAltitude(day, apparentAltitude, corrections), isAfterTransit, isLatest);
        }

        /// <summary>
        /// Geometric altitude of the centre of the sun for an apparent altitude of its upper limb
        /// (Eq. 4.90), with the corrections Table 6.1 names for the phenomenon.
        /// </summary>
        private double GetGeometricAltitude(SolarDay day, double apparentAltitude, Corrections corrections)
        {
            double altitude = apparentAltitude;

            if (corrections.Height)
            {
                altitude -= _heightCorrection;
            }

            if (corrections.Radius)
            {
                altitude -= corrections.UsesSmallestValues ? SmallestSolarRadius : LargestSolarRadius;
            }

            if (corrections.Refraction)
            {
                altitude -= corrections.UsesSmallestValues && apparentAltitude < 5.0
                    ? SmallestHorizonRefraction
                    : GetRefraction(apparentAltitude);
            }

            if (corrections.Dip)
            {
                altitude += _dipRefraction;
            }

            if (corrections.Parallax)
            {
                // one evaluation with the normalised parallax instead of an iteration (Eq. 6.41 to 6.43)
                altitude += GetParallax(altitude + SolarParallax, day.NorthernLatitude, day.GetPosition(12.0).Distance);
            }

            return altitude;
        }

        /// <summary>
        /// Atmospheric refraction in degrees (Eq. 4.71 and 4.73), evaluated at the apparent altitude
        /// as in Table 6.2 (F-06).
        /// </summary>
        private static double GetRefraction(double apparentAltitude)
        {
            return apparentAltitude < 5.0
                ? HorizonRefraction
                : 1.02 / (60.0 * Math.Tan((apparentAltitude + (10.3 / (apparentAltitude + 5.11))) * RadiansPerDegree));
        }

        /// <summary>Parallax of the sun in degrees (Eq. 4.49 to 4.52).</summary>
        private double GetParallax(double altitude, double latitude, double distance)
        {
            double tangentOfLatitude = Math.Tan(latitude * RadiansPerDegree);
            double reducedLatitude = Math.Atan(PolarRadius / EquatorialRadius * tangentOfLatitude);
            double geocentricLatitude = Math.Atan(PolarRadius * PolarRadius / (EquatorialRadius * EquatorialRadius) * tangentOfLatitude);

            double observerDistance = (Math.Cos(reducedLatitude)
                + (_geometry.HorizonElevation / 1000.0 / EquatorialRadius * Math.Cos(latitude * RadiansPerDegree)))
                / Math.Cos(geocentricLatitude);

            return Math.Asin(observerDistance * Math.Sin(SolarParallax / distance * RadiansPerDegree) * Math.Cos(altitude * RadiansPerDegree)) * DegreesPerRadian;
        }

        #endregion Altitudes and corrections

        #region Rounding and result

        /// <summary>Earliest times are rounded down to the minute (section 4.2.2).</summary>
        private static int RoundDown(double hours)
        {
            return (int)Math.Floor((hours * 60.0) + 1e-9);
        }

        /// <summary>For latest times every started minute is rounded up (section 4.2.2).</summary>
        private static int RoundUp(double hours)
        {
            return (int)Math.Ceiling((hours * 60.0) - 1e-9);
        }

        /// <summary>
        /// Keeps the unrounded time of a phenomenon together with the values of the solution that
        /// was found last, i.e. the one of this phenomenon.
        /// </summary>
        private void Record(EAcarogluTime time, double hours)
        {
            Details[time] = new AcarogluTimeDetail(hours, _day.TakeLastSolution());
        }

        /// <summary>A time that is derived from other times; earliest time, rounded down.</summary>
        private void AddDerived(EAcarogluTime time, double hours)
        {
            _day.TakeLastSolution();
            Details[time] = new AcarogluTimeDetail(hours, Solution: null);
            Add(time, RoundDown(hours));
        }

        private void Add(EAcarogluTime time, int minuteOfDate, bool isArtificial = false)
        {
            _result[time] = new AcarogluTimeResult(GetInstant(minuteOfDate), isArtificial);
        }

        /// <summary>
        /// The other extreme of a time, rounded as the dissertation prescribes for that kind of
        /// extreme (section 4.2.2). Nothing is added if the sun does not reach the altitude.
        /// </summary>
        private void AddOpposite(EAcarogluTime time, double? hours, bool isLatest)
        {
            // the solution of the other extreme must not be taken for the one of the next time
            _day.TakeLastSolution();

            if (hours is double found)
            {
                AddOpposite(time, isLatest ? RoundUp(found) : RoundDown(found));
            }
        }

        private void AddOpposite(EAcarogluTime time, int minuteOfDate)
        {
            OppositeExtremes[time] = new AcarogluTimeResult(GetInstant(minuteOfDate), IsArtificial: false);
        }

        private Instant GetInstant(int minuteOfDate)
        {
            return _date.AtMidnight().WithOffset(_utcOffset).ToInstant() + Duration.FromMinutes(minuteOfDate);
        }

        #endregion Rounding and result
    }
}

/// <summary>An unrounded time with its intermediate values.</summary>
/// <param name="Hours">Hours since 00:00 of the date at its UTC offset; above 24 on the following date.</param>
/// <param name="Solution">How the time was found, or null for a time that is not found from an altitude.</param>
internal readonly record struct AcarogluTimeDetail(double Hours, SolarSolution? Solution);
