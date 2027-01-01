using NodaTime;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Management;

/// <summary>Calculates the derived times; runs on the server only, the app asks it for them.</summary>
public class DerivedTimeService : IDerivedTimeService
{
    public Task<List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)>> GetDerivedTimesAsync(
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times,
        List<GenericSettingConfiguration> configurations,
        CancellationToken cancellationToken)
    {
        var day = new DynamicPrayerTimesDay();
        foreach ((ETimeType timeType, ZonedDateTime time) in times)
        {
            day.SetSpecificPrayerTimeDateTime(timeType, time);
        }

        return Task.FromResult(Calculate(day, configurations).ToList());
    }

    private static IEnumerable<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> Calculate(DynamicPrayerTimesDay prayerTimeEntity, List<GenericSettingConfiguration> configurations)
    {
        if (prayerTimeEntity.Dhuhr?.Start is not null
            && configurations.Find(x => x.TimeType == ETimeType.DuhaEnd) is GenericSettingConfiguration duhaConfig
            && duhaConfig.IsTimeShown)
        {
            yield return (
                ETimeType.DuhaEnd,
                prayerTimeEntity.Dhuhr.Start.Value.PlusMinutes(duhaConfig.MinuteAdjustment));
        }

        if (prayerTimeEntity.Maghrib?.Start is not null
            && configurations.Find(x => x.TimeType == ETimeType.MaghribSufficientTime) is GenericSettingConfiguration maghribSufficientTimeConfig
            && maghribSufficientTimeConfig.IsTimeShown)
        {
            yield return (
                ETimeType.MaghribSufficientTime,
                prayerTimeEntity.Maghrib.Start.Value.PlusMinutes(maghribSufficientTimeConfig.MinuteAdjustment));
        }

        if (prayerTimeEntity.Asr?.End - prayerTimeEntity.Fajr?.Start is Duration dayDuration)
        {
            Duration quarterOfDayDuration = dayDuration / 4.0;
            yield return (
                ETimeType.DuhaQuarterOfDay,
                prayerTimeEntity.Fajr.Start.Value + quarterOfDayDuration);

            Duration halfOfDayDuration = dayDuration / 2.0;
            yield return (
                ETimeType.DuhaHalfOfDay,
                prayerTimeEntity.Fajr.Start.Value + halfOfDayDuration);
        }

        if (prayerTimeEntity.Isha?.End - prayerTimeEntity.Maghrib?.Start is Duration nightDuration)
        {
            Duration thirdOfNightDuration = nightDuration / 3.0;

            yield return (
                ETimeType.IshaFirstThird,
                prayerTimeEntity.Maghrib.Start.Value + thirdOfNightDuration);

            Duration halfOfNightDuration = nightDuration / 2.0;

            yield return (
                ETimeType.IshaMidnight,
                prayerTimeEntity.Maghrib.Start.Value + halfOfNightDuration);

            Duration twoThirdsOfNightDuration = nightDuration * (2.0 / 3.0);

            yield return (
                ETimeType.IshaSecondThird,
                prayerTimeEntity.Maghrib.Start.Value + twoThirdsOfNightDuration);
        }
    }
}
