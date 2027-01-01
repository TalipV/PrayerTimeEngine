namespace PrayerTimeEngine.Core.Domain.ApiAccess;

/// <summary>
/// The access token of the app's API. Without one the app has no source for places and prayer times.
/// </summary>
public interface IApiAccessService
{
    /// <summary>A token is stored and the API has not refused it so far.</summary>
    bool HasAccess { get; }

    /// <summary>The API no longer works with this version of the app; only an update helps.</summary>
    bool IsAppOutdated { get; }

    /// <summary>The stored token, also one the API has refused since; empty if there never was one.</summary>
    string LastToken { get; }

    /// <summary>
    /// Asks the API whether the token is valid and stores it if so. Throws an
    /// <see cref="Models.ExternalServiceException"/> if the API could not be asked.
    /// </summary>
    Task<bool> TryUseTokenAsync(string token, CancellationToken cancellationToken);

    /// <summary>
    /// Asks the API at the start of the app. Finds out at the same time whether the token is still
    /// valid (<see cref="HasAccess"/>) and the app recent enough (<see cref="IsAppOutdated"/>).
    /// </summary>
    /// <returns>Whether the server was updated since the stored times came from it, so they may be wrong.</returns>
    Task<bool> HasServerChangedAsync(CancellationToken cancellationToken);

    /// <summary>Deletes the times stored on the device, after <see cref="HasServerChangedAsync"/> said so.</summary>
    Task DeleteStoredTimesAsync(CancellationToken cancellationToken);
}
