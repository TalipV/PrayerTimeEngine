using System.Net;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

internal sealed class ApiAccessService(IBackendApiClient backendApiClient, BackendTokenStore tokenStore) : IApiAccessService
{
    public bool HasAccess => tokenStore.Token.Length != 0;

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
}
