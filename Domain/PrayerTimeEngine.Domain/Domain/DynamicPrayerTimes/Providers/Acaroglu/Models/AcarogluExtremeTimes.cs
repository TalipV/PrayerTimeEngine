namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>Which extreme time the dissertation calculates for which phenomenon.</summary>
public static class AcarogluExtremeTimes
{
    /// <summary>
    /// Whether the dissertation calculates the latest time (t_max) of a phenomenon; otherwise it
    /// calculates the earliest one (t_min). Table 4.2 of the dissertation.
    /// </summary>
    /// <remarks>
    /// The two times that are not in that table count as latest times:
    /// <see cref="EAcarogluTime.MorningDegree"/> by our own choice, and
    /// <see cref="EAcarogluTime.Qibla"/> has only one time, the one of the centre of the place.
    /// </remarks>
    public static bool IsLatestInDissertation(EAcarogluTime time)
    {
        return time switch
        {
            EAcarogluTime.Imsak
                or EAcarogluTime.DahwaKubra
                or EAcarogluTime.Istiwa
                or EAcarogluTime.Isfirar
                or EAcarogluTime.IshtibakNujum
                or EAcarogluTime.ThuluthLayl
                or EAcarogluTime.NisfLayl => false,
            _ => true,
        };
    }

    /// <summary>
    /// The time of a phenomenon for the wanted extreme. Where the other extreme than the
    /// dissertation's is wanted but there is none (a rule for high latitudes decided the time, or
    /// it is artificial), the dissertation's time is returned.
    /// </summary>
    /// <returns>The time, or null if the phenomenon has no time on that date.</returns>
    public static AcarogluTimeResult? GetTime(this AcarogluDayTimes dayTimes, EAcarogluTime time, EAcarogluExtremeTime extremeTime)
    {
        ArgumentNullException.ThrowIfNull(dayTimes);

        bool isOtherExtremeWanted = extremeTime switch
        {
            EAcarogluExtremeTime.Earliest => IsLatestInDissertation(time),
            EAcarogluExtremeTime.Latest => !IsLatestInDissertation(time),
            _ => false,
        };

        if (isOtherExtremeWanted && dayTimes.OppositeExtremes.TryGetValue(time, out AcarogluTimeResult other))
        {
            return other;
        }

        return dayTimes.Times.TryGetValue(time, out AcarogluTimeResult regular) ? regular : null;
    }
}
