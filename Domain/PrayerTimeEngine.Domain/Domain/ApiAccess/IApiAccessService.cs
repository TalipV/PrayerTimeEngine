namespace PrayerTimeEngine.Core.Domain.ApiAccess;

/// <summary>
/// The access token of the app's API. Without one the app has no source for places and prayer times.
/// </summary>
public interface IApiAccessService
{
    /// <summary>A token is stored and the API has not refused it so far.</summary>
    bool HasAccess { get; }

    /// <summary>The stored token, also one the API has refused since; empty if there never was one.</summary>
    string LastToken { get; }

    /// <summary>
    /// Asks the API whether the token is valid and stores it if so. Throws an
    /// <see cref="Models.ExternalServiceException"/> if the API could not be asked.
    /// </summary>
    Task<bool> TryUseTokenAsync(string token, CancellationToken cancellationToken);
}
