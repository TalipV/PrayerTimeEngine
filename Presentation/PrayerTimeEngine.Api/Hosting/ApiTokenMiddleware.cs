using PrayerTimeEngine.Core.Common;

namespace PrayerTimeEngine.Api.Hosting;

/// <summary>
/// Every request to an <see cref="ApiArea"/> needs a valid token of that area. It comes in the
/// header X-App-Key. (Not in Authorization:
/// the output cache skips requests with that header, and each would cost LocationIQ quota.)
/// The app also sends its version; one that is too old is refused, whatever its token.
/// </summary>
public class ApiTokenMiddleware(RequestDelegate next, ApiTokenStore tokenStore)
{
    public const string HeaderName = "X-App-Key";
    public const string AppVersionHeaderName = "X-App-Version";

    public async Task InvokeAsync(HttpContext context)
    {
        ApiArea? area = ApiArea.All.FirstOrDefault(area => context.Request.Path.StartsWithSegments(area.PathPrefix));
        if (area is not null
            && context.Request.Headers[AppVersionHeaderName].ToString() is { Length: > 0 } appVersion
            && ReleaseVersion.IsNewer(area.MinimumAppVersion, appVersion))
        {
            await ErrorResponses.Create(StatusCodes.Status426UpgradeRequired, $"This version of the app is too old, at least {area.MinimumAppVersion} is needed").ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        if (area is not null && !tokenStore.IsValid(area, context.Request.Headers[HeaderName]))
        {
            await ErrorResponses.Create(StatusCodes.Status401Unauthorized, $"Missing, expired or disabled token ({HeaderName})").ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }
}
