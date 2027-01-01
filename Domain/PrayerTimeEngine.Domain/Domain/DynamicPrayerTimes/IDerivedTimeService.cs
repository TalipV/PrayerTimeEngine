using NodaTime;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;

/// <summary>
/// The times of a day that no provider is asked for, because they follow from other times of that
/// day (e.g. the middle of the night).
/// </summary>
public interface IDerivedTimeService
{
    /// <param name="times">The known times of one day, with the user's minutes already added.</param>
    /// <param name="configurations">The settings of the derived times that have any.</param>
    Task<List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>> GetDerivedTimesAsync(
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times,
        List<GenericSettingConfiguration> configurations,
        CancellationToken cancellationToken);
}
