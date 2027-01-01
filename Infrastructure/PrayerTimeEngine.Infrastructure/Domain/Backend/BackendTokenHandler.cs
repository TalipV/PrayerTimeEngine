using System.Net;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Domain.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

/// <summary>The API token on this device. A refused token is kept aside, so it does not have to be typed again once it is renewed.</summary>
internal sealed class BackendTokenStore(IPreferenceService preferenceService)
{
    private const string TOKEN_KEY = "API_TOKEN";
    private const string REFUSED_TOKEN_KEY = "API_TOKEN_REFUSED";

    public string Token => preferenceService.GetValue(TOKEN_KEY, string.Empty);

    public string LastToken => Token is { Length: > 0 } token ? token : preferenceService.GetValue(REFUSED_TOKEN_KEY, string.Empty);

    public void Save(string token) => preferenceService.SetValue(TOKEN_KEY, token);

    public void MarkAsRefused(string token)
    {
        // not if another token was entered in the meantime
        if (Token == token)
        {
            preferenceService.SetValue(REFUSED_TOKEN_KEY, token);
            preferenceService.SetValue(TOKEN_KEY, string.Empty);
        }
    }
}

/// <summary>Sends the stored token with every request; without a token nothing is sent at all.</summary>
internal sealed class BackendTokenHandler(BackendTokenStore tokenStore, string serviceName) : DelegatingHandler
{
    public const string HeaderName = "X-App-Key";

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // the check of a newly entered token brings its own
        if (request.Headers.Contains(HeaderName))
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        string token = tokenStore.Token;
        if (token.Length == 0)
        {
            throw new ExternalServiceException(serviceName, EExternalServiceFailure.RequestRejected, (int)HttpStatusCode.Unauthorized, details: "no access token");
        }

        request.Headers.Add(HeaderName, token);
        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            tokenStore.MarkAsRefused(token);
        }

        return response;
    }
}
