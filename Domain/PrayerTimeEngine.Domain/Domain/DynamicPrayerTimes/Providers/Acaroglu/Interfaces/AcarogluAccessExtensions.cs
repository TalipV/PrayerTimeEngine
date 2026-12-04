using PrayerTimeEngine.Core.Common.Enum;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;

/// <summary>What of the app is shown depending on <see cref="IAcarogluAccessService.IsUnlocked"/>.</summary>
public static class AcarogluAccessExtensions
{
    /// <summary>Whether a provider is offered on this device.</summary>
    public static bool IsAvailable(this IAcarogluAccessService accessService, EDynamicPrayerTimeProviderType provider)
    {
        ArgumentNullException.ThrowIfNull(accessService);
        return provider != EDynamicPrayerTimeProviderType.Acaroglu || accessService.IsUnlocked;
    }

    /// <summary>
    /// Whether a time is offered on this device. A time that only the local calculation after
    /// Acaroğlu knows is not, as long as that calculation is locked.
    /// </summary>
    public static bool IsAvailable(this IAcarogluAccessService accessService, ETimeType timeType, TimeTypeAttributeService timeTypeAttributeService)
    {
        ArgumentNullException.ThrowIfNull(accessService);
        ArgumentNullException.ThrowIfNull(timeTypeAttributeService);

        return accessService.IsUnlocked
            || !timeTypeAttributeService.TimeTypeCompatibleSources.TryGetValue(timeType, out IReadOnlyList<EDynamicPrayerTimeProviderType>? providers)
            || providers.Any(x => x is not (EDynamicPrayerTimeProviderType.None or EDynamicPrayerTimeProviderType.Acaroglu));
    }
}
