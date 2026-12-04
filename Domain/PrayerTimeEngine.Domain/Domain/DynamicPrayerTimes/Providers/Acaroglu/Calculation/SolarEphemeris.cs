using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation.Data;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Calculation;

/// <summary>
/// Apparent position of the sun as used by Acaroğlu's dissertation, section 4.1: the full VSOP87D
/// series, the FK5 conversion, the IAU 1980 nutation, the aberration, Laskar's obliquity and a
/// Fourier correction towards the DE440 ephemeris (Eq. 4.20 to 4.48).
/// </summary>
/// <remarks>
/// The equation numbers refer to the dissertation; the formulas and the reasons for every reading
/// are in docs/acaroglu/specification.md, section 1.1.
/// </remarks>
internal static class SolarEphemeris
{
    private const double DegreesPerRadian = 180.0 / Math.PI;
    private const double RadiansPerDegree = Math.PI / 180.0;
    private const double ArcsecondsPerDegree = 3600.0;
    private const double J2000 = 2451545.0;

    /// <summary>Tropical year in days, the period of the Fourier correction (Eq. 4.46).</summary>
    private const double TropicalYear = 365.2421896698;

    // Table 4.1 as printed in the dissertation (arcseconds, n = 5): cosine and sine coefficients
    // of the declination and of the right ascension.
    private static readonly double[] s_dissertationDeclinationCosine = [0.000576470783, -0.516111904156, -0.034705370391, -0.024115430859, -0.001197975947, -0.000479588532];
    private static readonly double[] s_dissertationDeclinationSine = [0, 0.966902481126, 0.011731113591, 0.001381039152, -0.000953626120, -0.000656405505];
    private static readonly double[] s_dissertationRightAscensionCosine = [2.746906040612, 0.065535781516, 0.128838960620, -0.001978850347, -0.004263143754, -0.000760031933];
    private static readonly double[] s_dissertationRightAscensionSine = [0, 0.065329241142, 0.194860014411, 0.011172090298, 0.009373057851, 0.000389528526];

    // Table 4.1 as replaced by the author's corrections to the first edition (arcseconds, n = 4).
    private static readonly double[] s_correctedDeclinationCosine = [0.000560, 0.035465, 0.000899, 0.001458, 0.000112];
    private static readonly double[] s_correctedDeclinationSine = [0, -0.048776, -0.000849, -0.000209, 0.000094];
    private static readonly double[] s_correctedRightAscensionCosine = [-0.100156, -0.001125, -0.005933, -0.000191, 0.000219];
    private static readonly double[] s_correctedRightAscensionSine = [0, 0.003063, -0.011505, -0.000416, -0.000670];

    // Variation of the sun's longitude for the aberration (Eq. 4.37), after Meeus, Astronomical
    // Algorithms, p. 168: per power of the time triples of (arcseconds, degrees, degrees per millennium).
    private static readonly double[][] s_longitudeVariation =
    [
        [
            118.568, 87.5287, 359993.7286,
            2.476, 85.0561, 719987.4571,
            1.376, 27.8502, 4452671.1152,
            0.119, 73.1375, 450368.8564,
            0.114, 337.2264, 329644.6718,
            0.086, 222.5400, 659289.3436,
            0.078, 162.8136, 9224659.7915,
            0.054, 82.5823, 1079981.1857,
            0.052, 171.5189, 225184.4282,
            0.034, 30.3214, 4092677.3866,
            0.033, 119.8105, 337181.4711,
            0.023, 247.5418, 299295.6151,
            0.023, 325.1526, 315559.5560,
            0.021, 155.1241, 675553.2846,
        ],
        [
            7.311, 333.4515, 359993.7286,
            0.305, 330.9814, 719987.4571,
            0.010, 328.5170, 1079981.1857,
        ],
        [
            0.309, 241.4518, 359993.7286,
            0.021, 205.0482, 719987.4571,
            0.004, 297.8610, 4452671.1152,
        ],
        [
            0.010, 154.7066, 359993.7286,
        ],
    ];

    /// <summary>Constant part of the variation of the sun's longitude in arcseconds (Meeus, p. 168).</summary>
    private const double LongitudeVariationConstant = 3548.193;

    internal static SolarPosition GetPosition(double julianEphemerisDay, EAcarogluAlgorithmVersion version)
    {
        // time from J2000.0 in Julian millennia (Eq. 4.23), centuries and units of 10 millennia
        double millennia = (julianEphemerisDay - J2000) / 365250.0;
        double centuries = 10.0 * millennia;
        double tenMillennia = millennia / 10.0;

        // heliocentric coordinates of the earth (Eq. 4.20 to 4.26)
        double heliocentricLongitude = EvaluateVsop(Vsop87DEarth.Longitude, millennia) * DegreesPerRadian;
        double heliocentricLatitude = EvaluateVsop(Vsop87DEarth.Latitude, millennia) * DegreesPerRadian;
        double distance = EvaluateVsop(Vsop87DEarth.Radius, millennia);

        // geocentric coordinates in the FK5 system (Eq. 4.27 to 4.29)
        double fk5Argument = (heliocentricLongitude + 180.0 - (1.397 * centuries) - (0.00031 * centuries * centuries)) * RadiansPerDegree;
        double geometricLongitude = heliocentricLongitude + 180.0 - (0.09033 / ArcsecondsPerDegree);
        double latitude = -heliocentricLatitude + (0.03916 / ArcsecondsPerDegree * (Math.Cos(fk5Argument) - Math.Sin(fk5Argument)));

        // nutation (Eq. 4.30 to 4.35 and 4.41)
        (double nutationInLongitude, double nutationInObliquity) = GetNutation(centuries);

        // aberration (Eq. 4.36 and 4.37)
        double aberration = -0.005775518 * distance * GetLongitudeVariation(millennia);

        // apparent longitude (Eq. 4.38) and true obliquity (Eq. 4.39 and 4.40)
        double longitude = (geometricLongitude + nutationInLongitude + aberration) * RadiansPerDegree;
        double obliquity = (GetMeanObliquity(tenMillennia) + nutationInObliquity) * RadiansPerDegree;
        double latitudeRadians = latitude * RadiansPerDegree;

        // equatorial coordinates (Eq. 4.17 and 4.18)
        double rightAscension = Math.Atan2(
            (Math.Sin(longitude) * Math.Cos(obliquity)) - (Math.Tan(latitudeRadians) * Math.Sin(obliquity)),
            Math.Cos(longitude)) * DegreesPerRadian;
        double declination = Math.Asin(
            (Math.Sin(latitudeRadians) * Math.Cos(obliquity)) + (Math.Cos(latitudeRadians) * Math.Sin(obliquity) * Math.Sin(longitude))) * DegreesPerRadian;

        // Fourier correction towards DE440 (Eq. 4.45 to 4.48)
        bool isDissertation = version == EAcarogluAlgorithmVersion.Dissertation;
        declination += EvaluateFourier(
            isDissertation ? s_dissertationDeclinationCosine : s_correctedDeclinationCosine,
            isDissertation ? s_dissertationDeclinationSine : s_correctedDeclinationSine,
            julianEphemerisDay) / ArcsecondsPerDegree;
        rightAscension += EvaluateFourier(
            isDissertation ? s_dissertationRightAscensionCosine : s_correctedRightAscensionCosine,
            isDissertation ? s_dissertationRightAscensionSine : s_correctedRightAscensionSine,
            julianEphemerisDay) / ArcsecondsPerDegree;

        // equation of time (Eq. 4.42 and 4.43)
        double meanLongitude = 280.4664567
            + (360007.6982779 * millennia)
            + (0.03032028 * Math.Pow(millennia, 2))
            + (Math.Pow(millennia, 3) / 49931.0)
            - (Math.Pow(millennia, 4) / 15300.0)
            - (Math.Pow(millennia, 5) / 2000000.0);
        double equationOfTime = meanLongitude - 0.0057183 - rightAscension + (nutationInLongitude * Math.Cos(obliquity));

        return new SolarPosition(declination, NormalizeSigned(equationOfTime), distance, obliquity * DegreesPerRadian);
    }

    private static double EvaluateVsop(double[][] series, double millennia)
    {
        double result = 0.0;
        double power = 1.0;

        foreach (double[] terms in series)
        {
            double sum = 0.0;

            // smallest terms first, so that they are not lost against the large ones
            for (int i = terms.Length - 3; i >= 0; i -= 3)
            {
                sum += terms[i] * Math.Cos(terms[i + 1] + (terms[i + 2] * millennia));
            }

            result += sum * power;
            power *= millennia;
        }

        return result;
    }

    /// <returns>Nutation in longitude and in obliquity, both in degrees.</returns>
    private static (double Longitude, double Obliquity) GetNutation(double centuries)
    {
        double squared = centuries * centuries;
        double cubed = squared * centuries;

        double moonAnomaly = 134.96298 + (477198.867398 * centuries) + (0.0086972 * squared) + (cubed / 56250.0);
        double sunAnomaly = 357.52772 + (35999.050340 * centuries) - (0.0001603 * squared) - (cubed / 300000.0);
        double moonLatitudeArgument = 93.27191 + (483202.017538 * centuries) - (0.0036825 * squared) + (cubed / 327270.0);
        double moonElongation = 297.85036 + (445267.111480 * centuries) - (0.0019142 * squared) + (cubed / 189474.0);
        double ascendingNode = 125.04452 - (1934.136261 * centuries) + (0.0020708 * squared) + (cubed / 450000.0);

        double longitude = 0.0;
        double obliquity = 0.0;
        double[] terms = Iau1980Nutation.Terms;

        for (int i = terms.Length - Iau1980Nutation.ColumnCount; i >= 0; i -= Iau1980Nutation.ColumnCount)
        {
            double argument = ((terms[i] * moonAnomaly)
                + (terms[i + 1] * sunAnomaly)
                + (terms[i + 2] * moonLatitudeArgument)
                + (terms[i + 3] * moonElongation)
                + (terms[i + 4] * ascendingNode)) * RadiansPerDegree;

            longitude += (terms[i + 5] + (terms[i + 6] * centuries)) * Math.Sin(argument);
            obliquity += (terms[i + 7] + (terms[i + 8] * centuries)) * Math.Cos(argument);
        }

        // the coefficients are given in 0.0001 arcseconds
        return (longitude / 36e6, obliquity / 36e6);
    }

    /// <returns>Variation of the sun's longitude in degrees (Eq. 4.37).</returns>
    private static double GetLongitudeVariation(double millennia)
    {
        double result = LongitudeVariationConstant;
        double power = 1.0;

        foreach (double[] terms in s_longitudeVariation)
        {
            for (int i = 0; i < terms.Length; i += 3)
            {
                result += terms[i] * power * Math.Sin((terms[i + 1] + (terms[i + 2] * millennia)) * RadiansPerDegree);
            }

            power *= millennia;
        }

        return result / ArcsecondsPerDegree;
    }

    /// <returns>Mean obliquity of the ecliptic in degrees after Laskar (Eq. 4.40).</returns>
    private static double GetMeanObliquity(double tenMillennia)
    {
        ReadOnlySpan<double> coefficients = [84381.448, -4680.93, -1.55, 1999.25, -51.38, -249.67, -39.05, 7.12, 27.87, 5.79, 2.45];
        double result = 0.0;

        for (int i = coefficients.Length - 1; i >= 0; i--)
        {
            result = (result * tenMillennia) + coefficients[i];
        }

        return result / ArcsecondsPerDegree;
    }

    /// <returns>Correction in arcseconds (Eq. 4.45).</returns>
    private static double EvaluateFourier(double[] cosine, double[] sine, double julianEphemerisDay)
    {
        double result = cosine[0];
        double phase = 2.0 * Math.PI * julianEphemerisDay / TropicalYear;

        for (int k = 1; k < cosine.Length; k++)
        {
            result += (cosine[k] * Math.Cos(k * phase)) + (sine[k] * Math.Sin(k * phase));
        }

        return result;
    }

    /// <summary>Brings an angle in degrees into the range from -180 (exclusive) to 180.</summary>
    private static double NormalizeSigned(double degrees)
    {
        double result = degrees % 360.0;

        if (result > 180.0)
        {
            result -= 360.0;
        }
        else if (result <= -180.0)
        {
            result += 360.0;
        }

        return result;
    }
}

/// <summary>Apparent geocentric position of the sun at one instant.</summary>
/// <param name="Declination">Declination in degrees.</param>
/// <param name="EquationOfTime">Equation of time in degrees (4 minutes of time per degree).</param>
/// <param name="Distance">Distance between earth and sun in AU.</param>
/// <param name="Obliquity">True obliquity of the ecliptic in degrees.</param>
internal readonly record struct SolarPosition(double Declination, double EquationOfTime, double Distance, double Obliquity);
