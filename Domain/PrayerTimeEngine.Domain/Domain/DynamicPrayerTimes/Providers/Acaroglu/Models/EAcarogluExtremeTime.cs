namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>
/// Which of the two extreme times of a phenomenon within the place is wanted: the earliest or the
/// latest time at which it occurs for anyone there.
/// </summary>
/// <remarks>
/// The dissertation calculates one of the two per phenomenon (Table 4.2). The other one is only
/// partly its own algorithm and is not checked against any of its tables
/// (docs/acaroglu/opposite-extremes.md).
/// </remarks>
public enum EAcarogluExtremeTime
{
    /// <summary>
    /// The extreme the dissertation chooses for the phenomenon: the latest time for the beginning
    /// of a prayer time, the earliest time for an end.
    /// </summary>
    AsInDissertation = 0,

    Earliest = 1,

    Latest = 2,
}
