namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>The times of one date with both extreme times of every phenomenon.</summary>
/// <param name="Times">
/// The times as the dissertation calculates them: per phenomenon the extreme its Table 4.2 names,
/// i.e. the latest time for the beginning of a prayer time and the earliest time for an end.
/// </param>
/// <param name="OppositeExtremes">
/// The other extreme of each phenomenon: the earliest time where <paramref name="Times"/> has the
/// latest one, and the other way round. Only partly the dissertation's own algorithm and not checked
/// against any of its tables (docs/acaroglu/opposite-extremes.md). A time is missing here when one of
/// the rules for high latitudes decided its time, and when it is artificial.
/// </param>
public sealed record AcarogluDayTimes(
    IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> Times,
    IReadOnlyDictionary<EAcarogluTime, AcarogluTimeResult> OppositeExtremes);
