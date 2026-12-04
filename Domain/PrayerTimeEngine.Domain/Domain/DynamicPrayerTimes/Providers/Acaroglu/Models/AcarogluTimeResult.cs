using NodaTime;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;

/// <summary>One calculated time, rounded to the minute as the dissertation prescribes.</summary>
/// <param name="Instant">The time.</param>
/// <param name="IsArtificial">
/// The phenomenon does not occur on that day; the time is an artificial one (taqdīr).
/// </param>
public readonly record struct AcarogluTimeResult(Instant Instant, bool IsArtificial);
