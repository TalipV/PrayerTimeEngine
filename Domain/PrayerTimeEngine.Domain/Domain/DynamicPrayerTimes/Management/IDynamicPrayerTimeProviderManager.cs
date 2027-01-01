using NodaTime;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Management;

public interface IDynamicPrayerTimeProviderManager
{
    Task<CalculatePrayerTimesResultVO> CalculatePrayerTimesAsync(int profileID, ZonedDateTime zoneDate, CancellationToken cancellationToken);

    /// <summary>
    /// Returns the day set for the profile only if it is already available, without ever triggering a
    /// (potentially networking) calculation. Meant for cheap, frequent consumers like the persistent
    /// notification that only want to render already calculated times and must not be blocked or fail
    /// when nothing has been calculated yet. Returns <c>false</c> (and a null <paramref name="daySet"/>)
    /// when no result is available; how availability is determined is an implementation detail.
    /// The returned day set may be partial when some providers failed; only
    /// <see cref="CalculatePrayerTimesAsync"/> reports the calculation errors.
    /// </summary>
    bool TryGetAlreadyCalculatedPrayerTimes(int profileID, ZonedDateTime zoneDate, out DynamicPrayerTimesDaySet daySet);

    /// <summary>
    /// Raised (on a background thread) with the profile ID when location data that was missing for the
    /// profile's place could be determined in the background (self-healing). Times of the profile
    /// calculated before lack the times of those providers, so consumers should reload them.
    /// </summary>
    event Action<int>? MissingLocationDataCompleted;

    /// <summary>
    /// Starts the look up of the location data that is missing for the places of all profiles, in
    /// the background and without waiting for it. Meant for the moment a provider becomes available
    /// (e.g. it was unlocked on this device), so that its location data is there before a time uses
    /// it. <see cref="MissingLocationDataCompleted"/> reports what was found.
    /// </summary>
    Task StartMissingLocationDataLookups(CancellationToken cancellationToken);

    /// <summary>
    /// Forgets the times in memory as well as all failures and their waiting times, so the next
    /// calculation asks again at once (e.g. a new access token was entered, or the server was updated).
    /// </summary>
    Task ForgetResults(CancellationToken cancellationToken);
}
