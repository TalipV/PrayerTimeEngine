using NodaTime;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;

/// <summary>
/// The standard algorithm of the dissertation (section 4.1) with its iterations for the inconstancy
/// of the declination, the equation of time and the rotation rate (section 4.2.1.3), for one civil
/// date and one place.
/// </summary>
/// <remarks>
/// All times are hours since 00:00 of the date at the given UTC offset; values above 24 belong to the
/// following date. All angles are degrees. Latitudes are always handled as northern ones: for a place
/// in the southern hemisphere the latitudes and the declination of the sun are mirrored.
/// </remarks>
internal sealed class SolarDay
{
    private const double RadiansPerDegree = Math.PI / 180.0;
    private const double DegreesPerRadian = 180.0 / Math.PI;
    private const double HoursPerMillisecond = 1.0 / 3600000.0;
    private const int MaximumIterations = 60;

    private readonly double _julianDayAtMidnightUtc;
    private readonly double _utcOffsetHours;
    private readonly double _standardOffsetHours;
    private readonly EAcarogluAlgorithmVersion _version;
    private readonly double _declinationSign;
    private readonly Dictionary<double, double> _transits = [];
    private readonly Dictionary<double, double> _lowerTransits = [];

    /// <param name="date">The civil date.</param>
    /// <param name="utcOffsetHours">UTC offset of the times in hours, including daylight saving time.</param>
    /// <param name="standardOffsetHours">UTC offset of the standard time of the place in hours.</param>
    /// <param name="geometry">The place.</param>
    /// <param name="version">State of the algorithm (decides the Fourier correction).</param>
    /// <param name="invertSeasons">The declination of the sun is negated (inʿikās al-fuṣūl, Eq. 6.25 to 6.28).</param>
    /// <param name="latitudeOverride">Replaces both latitudes of the place (aqrab al-bilād, already mirrored to north).</param>
    internal SolarDay(
        LocalDate date,
        double utcOffsetHours,
        double standardOffsetHours,
        AcarogluCityGeometry geometry,
        EAcarogluAlgorithmVersion version,
        bool invertSeasons = false,
        double? latitudeOverride = null)
    {
        _julianDayAtMidnightUtc = date.AtMidnight().InUtc().ToInstant().ToJulianDate();
        _utcOffsetHours = utcOffsetHours;
        _standardOffsetHours = standardOffsetHours;
        _version = version;

        bool isSouthern = (geometry.SouthernmostLatitude + geometry.NorthernmostLatitude) < 0.0;
        _declinationSign = (isSouthern ? -1.0 : 1.0) * (invertSeasons ? -1.0 : 1.0);

        SouthernLatitude = latitudeOverride ?? (isSouthern ? -geometry.NorthernmostLatitude : geometry.SouthernmostLatitude);
        NorthernLatitude = latitudeOverride ?? (isSouthern ? -geometry.SouthernmostLatitude : geometry.NorthernmostLatitude);
        WesternLongitude = geometry.WesternmostLongitude;
        EasternLongitude = geometry.EasternmostLongitude;

        Rate = CalculateRate();
    }

    /// <summary>The latitude closer to the equator (ϕ_min).</summary>
    internal double SouthernLatitude { get; }

    /// <summary>The latitude closer to the pole (ϕ_max).</summary>
    internal double NorthernLatitude { get; }

    /// <summary>θ_min.</summary>
    internal double WesternLongitude { get; }

    /// <summary>θ_max.</summary>
    internal double EasternLongitude { get; }

    /// <summary>Rotation rate of the date in degrees per hour (Eq. 4.81 to 4.86).</summary>
    internal double Rate { get; }

    private SolarSolution? _lastSolution;

    /// <summary>
    /// What the last successful call of <see cref="GetTimeOfAltitude"/> since the previous call of this
    /// method found. Only for the intermediate values the tests compare with the dissertation.
    /// </summary>
    internal SolarSolution? TakeLastSolution()
    {
        SolarSolution? solution = _lastSolution;
        _lastSolution = null;
        return solution;
    }

    internal SolarPosition GetPosition(double time)
    {
        SolarPosition position = SolarEphemeris.GetPosition(_julianDayAtMidnightUtc + ((time - _utcOffsetHours) / 24.0), _version);
        return position with { Declination = position.Declination * _declinationSign };
    }

    internal double GetDeclination(double time)
    {
        return GetPosition(time).Declination;
    }

    /// <summary>Upper meridian passage at a longitude (Eq. 4.12, iterated as in Eq. 4.87 and 4.88).</summary>
    internal double GetTransit(double longitude)
    {
        if (_transits.TryGetValue(longitude, out double cached))
        {
            return cached;
        }

        double time = 0.0;

        for (int i = 0; i < MaximumIterations; i++)
        {
            double next = 12.0 - (GetPosition(time).EquationOfTime / 15.0) + GetLongitudeTerm(longitude, Rate);
            bool isConverged = Math.Abs(next - time) < HoursPerMillisecond;
            time = next;

            if (isConverged)
            {
                break;
            }
        }

        _transits[longitude] = time;
        return time;
    }

    /// <summary>Lower meridian passage at a longitude in the night that ends on this date (Eq. 4.80).</summary>
    internal double GetLowerTransit(double longitude)
    {
        if (_lowerTransits.TryGetValue(longitude, out double cached))
        {
            return cached;
        }

        double time = 0.0;

        for (int i = 0; i < MaximumIterations; i++)
        {
            double next = GetLowerTransitOnce(time, Rate, longitude);
            bool isConverged = Math.Abs(next - time) < HoursPerMillisecond;
            time = next;

            if (isConverged)
            {
                break;
            }
        }

        _lowerTransits[longitude] = time;
        return time;
    }

    /// <summary>Lowest altitude of the sun in the night that ends on this date (Eq. 4.3).</summary>
    internal double GetMinimumAltitude(double latitude, double longitude)
    {
        return -90.0 + latitude + GetDeclination(GetLowerTransit(longitude));
    }

    /// <summary>Altitude of the sun at its upper meridian passage (Eq. 4.2).</summary>
    internal double GetMaximumAltitude(double latitude, double longitude)
    {
        return 90.0 - latitude + GetDeclination(GetTransit(longitude));
    }

    /// <summary>Geometric altitude of the sun at a time and a point.</summary>
    internal double GetAltitude(double time, double latitude, double longitude)
    {
        double hourAngle = (time - GetTransit(longitude)) * Rate * RadiansPerDegree;
        double declination = GetDeclination(time) * RadiansPerDegree;
        double latitudeRadians = latitude * RadiansPerDegree;

        return Math.Asin(
            (Math.Sin(latitudeRadians) * Math.Sin(declination))
            + (Math.Cos(latitudeRadians) * Math.Cos(declination) * Math.Cos(hourAngle))) * DegreesPerRadian;
    }

    /// <summary>
    /// The latest or the earliest time within the place at which the sun has a geometric altitude,
    /// before or after its meridian passage (Eq. 4.79 and 4.89 with the choice of the outermost
    /// coordinates of section 4.2.1.1).
    /// </summary>
    /// <param name="altitude">Geometric altitude in degrees.</param>
    /// <param name="isAfterTransit">Post-meridiem phenomenon.</param>
    /// <param name="isLatest">The latest time (t_max) is wanted, otherwise the earliest one (t_min).</param>
    /// <param name="latitude">Fixes the latitude instead of choosing the outermost one.</param>
    /// <param name="startsAtLowerTransit">
    /// The iteration starts at the lower meridian passage. Needed for nocturnal phenomena near the
    /// limit of a latitude zone: the altitude exists for the declination of the night, but not for
    /// the declination at noon.
    /// </param>
    /// <param name="treatsMissingAsLowerTransit">
    /// An altitude just below the lowest one of the night counts as the lowest one (Eq. 6.17).
    /// </param>
    /// <returns>The time, or null if the sun does not reach the altitude.</returns>
    internal double? GetTimeOfAltitude(
        double altitude,
        bool isAfterTransit,
        bool isLatest,
        double? latitude = null,
        bool startsAtLowerTransit = false,
        bool treatsMissingAsLowerTransit = false)
    {
        // latest times belong to the westernmost longitude, earliest times to the easternmost one
        double longitude = isLatest ? WesternLongitude : EasternLongitude;
        double transit = GetTransit(longitude);

        // the latest post-meridiem and the earliest ante-meridiem time need the larger hour angle
        bool needsLargerHourAngle = isLatest == isAfterTransit;

        double time = startsAtLowerTransit || treatsMissingAsLowerTransit ? GetLowerTransit(longitude) : transit;
        var solution = default(SolarSolution);

        for (int i = 0; i < MaximumIterations; i++)
        {
            double declination = GetDeclination(time);
            double? hourAngle;
            double usedLatitude;

            if (latitude is double fixedLatitude)
            {
                hourAngle = GetHourAngle(altitude, fixedLatitude, declination);
                usedLatitude = fixedLatitude;
            }
            else
            {
                double? southern = GetHourAngle(altitude, SouthernLatitude, declination);
                double? northern = GetHourAngle(altitude, NorthernLatitude, declination);

                bool usesNorthern = (southern, northern) switch
                {
                    (double s, double n) => needsLargerHourAngle ? n > s : n < s,
                    (null, double) => true,
                    _ => false,
                };

                hourAngle = usesNorthern ? northern : southern;
                usedLatitude = usesNorthern ? NorthernLatitude : SouthernLatitude;
            }

            if (hourAngle is null && treatsMissingAsLowerTransit)
            {
                hourAngle = 180.0;
            }

            if (hourAngle is not double foundHourAngle)
            {
                return null;
            }

            double next = transit + ((isAfterTransit ? foundHourAngle : -foundHourAngle) / Rate);
            bool isConverged = Math.Abs(next - time) < HoursPerMillisecond;
            time = next;
            solution = new SolarSolution(altitude, foundHourAngle, declination, usedLatitude, longitude);

            if (isConverged)
            {
                break;
            }
        }

        _lastSolution = solution;
        return time;
    }

    /// <summary>Azimuth of the sun at a time and a point, in degrees from north over east.</summary>
    internal double GetAzimuth(double time, double latitude, double longitude)
    {
        double hourAngle = (time - GetTransit(longitude)) * Rate * RadiansPerDegree;
        double declination = GetDeclination(time) * RadiansPerDegree;
        double latitudeRadians = latitude * RadiansPerDegree;

        double azimuth = Math.Atan2(
            -Math.Cos(declination) * Math.Sin(hourAngle),
            (Math.Sin(declination) * Math.Cos(latitudeRadians)) - (Math.Cos(declination) * Math.Sin(latitudeRadians) * Math.Cos(hourAngle))) * DegreesPerRadian;

        return azimuth < 0.0 ? azimuth + 360.0 : azimuth;
    }

    /// <summary>
    /// The time at which the sun stands in a direction at one point, with its geometric altitude
    /// then (Eq. 5.21 and 5.23 for the altitude of an azimuth, Eq. 4.10 for the time of that
    /// altitude, the declination iterated at the time itself).
    /// </summary>
    /// <param name="azimuth">Direction in degrees from north over east, from 0 up to 360.</param>
    /// <param name="latitude">Latitude of the point, as a northern one.</param>
    /// <param name="longitude">Longitude of the point.</param>
    /// <returns>The time and the altitude, or null if the sun never stands in that direction on the date.</returns>
    /// <remarks>
    /// Eq. 5.21 gives the angle at the sun through its sine, which leaves an acute and an obtuse
    /// angle. The acute one is right wherever the sun culminates on the side of the equator, i.e.
    /// outside the tropics; the obtuse one is only tried if the acute one does not lead back to the
    /// azimuth. That second attempt and the check are ours, not the dissertation's.
    /// </remarks>
    internal (double Time, double Altitude)? GetTimeOfAzimuth(double azimuth, double latitude, double longitude)
    {
        return FindTimeOfAzimuth(azimuth, latitude, longitude, usesObtuseAngle: false)
            ?? FindTimeOfAzimuth(azimuth, latitude, longitude, usesObtuseAngle: true);
    }

    private (double Time, double Altitude)? FindTimeOfAzimuth(double azimuth, double latitude, double longitude, bool usesObtuseAngle)
    {
        const double AzimuthTolerance = 0.01;

        double transit = GetTransit(longitude);
        bool isAfterTransit = azimuth > 180.0;
        double azimuthRadians = azimuth * RadiansPerDegree;
        double latitudeRadians = latitude * RadiansPerDegree;

        double time = transit;
        double altitude = 0.0;

        for (int i = 0; i < MaximumIterations; i++)
        {
            double declination = GetDeclination(time);
            double declinationRadians = declination * RadiansPerDegree;

            // Eq. 5.21
            double sineOfAngleAtSun = Math.Sin(azimuthRadians) * Math.Cos(latitudeRadians) / Math.Cos(declinationRadians);

            if (sineOfAngleAtSun is < -1.0 or > 1.0)
            {
                return null;
            }

            double angleAtSun = Math.Asin(sineOfAngleAtSun);

            if (usesObtuseAngle)
            {
                angleAtSun = Math.PI - angleAtSun;
            }

            // Eq. 5.23
            double sineOfAltitude =
                ((Math.Sin(latitudeRadians) * Math.Sin(declinationRadians))
                    - (Math.Cos(latitudeRadians) * Math.Cos(declinationRadians) * Math.Cos(azimuthRadians) * Math.Cos(angleAtSun)))
                / (1.0 - (Math.Cos(latitudeRadians) * Math.Cos(declinationRadians) * Math.Sin(azimuthRadians) * Math.Sin(angleAtSun)));

            if (double.IsNaN(sineOfAltitude) || sineOfAltitude is < -1.0 or > 1.0)
            {
                return null;
            }

            altitude = Math.Asin(sineOfAltitude) * DegreesPerRadian;

            if (GetHourAngle(altitude, latitude, declination) is not double hourAngle)
            {
                return null;
            }

            double next = transit + ((isAfterTransit ? hourAngle : -hourAngle) / Rate);
            bool isConverged = Math.Abs(next - time) < HoursPerMillisecond;
            time = next;

            if (isConverged)
            {
                break;
            }
        }

        // the sine of Eq. 5.21 does not tell the two angles apart: only a time at which the sun
        // really stands in the direction counts
        double difference = Math.Abs(GetAzimuth(time, latitude, longitude) - azimuth);
        difference = Math.Min(difference, 360.0 - difference);

        return difference <= AzimuthTolerance ? (time, altitude) : null;
    }

    /// <summary>Hour angle of a geometric altitude (Eq. 4.10), or null if the sun does not reach it.</summary>
    private static double? GetHourAngle(double altitude, double latitude, double declination)
    {
        double latitudeRadians = latitude * RadiansPerDegree;
        double declinationRadians = declination * RadiansPerDegree;

        double cosine = (Math.Sin(altitude * RadiansPerDegree) - (Math.Sin(latitudeRadians) * Math.Sin(declinationRadians)))
            / (Math.Cos(latitudeRadians) * Math.Cos(declinationRadians));

        return cosine is < -1.0 or > 1.0 ? null : Math.Acos(cosine) * DegreesPerRadian;
    }

    private double GetLowerTransitOnce(double time, double rate, double longitude)
    {
        return -(GetPosition(time).EquationOfTime / 15.0) + GetLongitudeTerm(longitude, rate);
    }

    /// <summary>
    /// The term of Eq. 4.12 and 4.80 that leads from local mean time to the clock time. The dissertation
    /// divides the distance to the meridian of the standard time by the rotation rate of the date and
    /// adds the hour of daylight saving time as a whole hour (findings F-09).
    /// </summary>
    private double GetLongitudeTerm(double longitude, double rate)
    {
        return (((_standardOffsetHours * 15.0) - longitude) / rate) + (_utcOffsetHours - _standardOffsetHours);
    }

    /// <summary>
    /// Length of the solar day as the time between two lower meridian passages (Eq. 4.81), found by
    /// the iteration of Eq. 4.82 to 4.86 with a precision goal of one millisecond.
    /// </summary>
    private double CalculateRate()
    {
        double longitude = WesternLongitude;
        double time = 0.0;
        double timeOfNextDay = 0.0;
        double rate = 15.0;
        double? previousDifference = null;

        for (int i = 0; i < MaximumIterations; i++)
        {
            double next = GetLowerTransitOnce(time, rate, longitude);
            double nextOfNextDay = GetLowerTransitOnce(timeOfNextDay + 24.0, rate, longitude);
            double difference = nextOfNextDay - next;

            rate = 360.0 / (24.0 + difference);
            time = next;
            timeOfNextDay = nextOfNextDay;

            if (previousDifference is double previous && Math.Abs(difference - previous) < HoursPerMillisecond)
            {
                break;
            }

            previousDifference = difference;
        }

        return rate;
    }
}

/// <summary>How a time was found: the intermediate values Table 6.2 of the dissertation lists.</summary>
/// <param name="Altitude">Geometric altitude of the sun in degrees (h).</param>
/// <param name="HourAngle">Hour angle in degrees (τ).</param>
/// <param name="Declination">Declination of the sun at that time in degrees (δ).</param>
/// <param name="Latitude">The latitude that was used (ϕ_min or ϕ_max).</param>
/// <param name="Longitude">The longitude that was used (θ_min or θ_max).</param>
internal readonly record struct SolarSolution(double Altitude, double HourAngle, double Declination, double Latitude, double Longitude);
