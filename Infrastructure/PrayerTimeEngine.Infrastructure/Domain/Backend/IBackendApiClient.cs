using Refit;

namespace PrayerTimeEngine.Core.Domain.Backend;

/// <summary>The app's own API (Presentation/PrayerTimeEngine.Api), the only source of its prayer times.</summary>
internal interface IBackendApiClient
{
    [Get("/v1/access")]
    Task<BackendAccessDTO> CheckAccessAsync(CancellationToken cancellationToken);

    /// <summary>Checks a token that is not stored yet.</summary>
    [Get("/v1/access")]
    Task<BackendAccessDTO> CheckAccessAsync([Header(BackendTokenHandler.HeaderName)] string token, CancellationToken cancellationToken);

    [Post("/v1/location-data")]
    Task<BackendLocationDataDTO> GetLocationDataAsync([Body] BackendLocationDataRequestDTO request, CancellationToken cancellationToken);

    [Post("/v1/prayer-times/dynamic")]
    Task<BackendPrayerTimesDTO> GetPrayerTimesAsync([Body] BackendPrayerTimesRequestDTO request, CancellationToken cancellationToken);

    [Post("/v1/prayer-times/derived")]
    Task<BackendPrayerTimesDTO> GetDerivedTimesAsync([Body] BackendDerivedTimesRequestDTO request, CancellationToken cancellationToken);

    [Get("/v1/mosques/{provider}")]
    Task<BackendMosqueDTO> GetMosqueAsync(string provider, [AliasAs("id")] string externalID, CancellationToken cancellationToken);

    [Get("/v1/prayer-times/mosque/{provider}/{externalID}")]
    Task<BackendMosqueTimesDTO> GetMosquePrayerTimesAsync(string provider, string externalID, [AliasAs("date")] string date, CancellationToken cancellationToken);
}
