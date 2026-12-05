using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Models.DTOs;
using Refit;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Services;

// Refit twin: the HTTP-specific contract. Infrastructure implementation detail.
// Official Waqti REST API (https://api.waqti.app, see https://www.waqti.app/developers), used
// without an API key and therefore rate-limited. See docs/waqti-api.md for the API key option.
// Only the versioned routes (/v1/...) are used: Waqti changes the unversioned /prayer/... routes
// without notice.
internal interface IWaqtiApiClient
{
    [Post("/v1/prayer/times/month")]
    Task<List<WaqtiDailyPrayerTimesResponseDTO>> GetMonthPrayerTimesAsync(
        [Body] WaqtiMonthPrayerTimesRequestDTO request,
        CancellationToken cancellationToken);
}

// Adapter: implements the Domain port by delegating to the Refit client.
internal sealed class WaqtiApiService(IWaqtiApiClient client) : IWaqtiApiService
{
    public Task<List<WaqtiDailyPrayerTimesResponseDTO>> GetMonthPrayerTimesAsync(
        WaqtiMonthPrayerTimesRequestDTO request,
        CancellationToken cancellationToken)
        => client.GetMonthPrayerTimesAsync(request, cancellationToken);
}
