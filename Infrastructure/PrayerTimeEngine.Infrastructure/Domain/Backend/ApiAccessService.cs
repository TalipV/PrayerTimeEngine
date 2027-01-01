using System.Net;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

internal sealed class ApiAccessService(IBackendApiClient backendApiClient, BackendTokenStore tokenStore, BackendCacheRepository cache) : IApiAccessService
{
    public bool HasAccess => tokenStore.Token.Length != 0;

    public bool IsAppOutdated => tokenStore.IsAppOutdated;

    public string LastToken => tokenStore.LastToken;

    public async Task<bool> TryUseTokenAsync(string token, CancellationToken cancellationToken)
    {
        token = token.Trim();

        // anything else is no token and could not be sent in a header
        if (token.Length == 0 || !token.All(x => char.IsAsciiLetterOrDigit(x) || x is '_' or '-'))
        {
            return false;
        }

        try
        {
            await backendApiClient.CheckAccessAsync(token, cancellationToken).ConfigureAwait(false);
        }
        catch (ExternalServiceException exception) when (exception.HttpStatusCode == (int)HttpStatusCode.Unauthorized)
        {
            return false;
        }

        tokenStore.Save(token);
        return true;
    }

    public async Task<bool> HasServerChangedAsync(CancellationToken cancellationToken)
    {
        BackendAccessDTO access = await backendApiClient.CheckAccessAsync(cancellationToken).ConfigureAwait(false);

        if (tokenStore.AnswersVersion.Length == 0)
        {
            // the first contact: nothing older can be stored
            tokenStore.AnswersVersion = access.AnswersVersion;
        }

        _serverVersion = access.AnswersVersion;
        return tokenStore.AnswersVersion != access.AnswersVersion;
    }

    public async Task DeleteStoredTimesAsync(CancellationToken cancellationToken)
    {
        await cache.DeleteAllAsync(cancellationToken).ConfigureAwait(false);

        if (_serverVersion is not null)
        {
            tokenStore.AnswersVersion = _serverVersion;
        }
    }

    private string? _serverVersion;
}
