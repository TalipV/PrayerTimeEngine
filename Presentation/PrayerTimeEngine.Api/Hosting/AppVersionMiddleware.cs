using PrayerTimeEngine.Core.Common;

namespace PrayerTimeEngine.Api.Hosting;

/// <summary>
/// The app sends its version with every request; one that is too old is refused and tells its users to
/// update. Other programs send none and are let through.
/// </summary>
public class AppVersionMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-App-Version";

    /// <summary>
    /// The oldest version of the app this API still works with. Raise it only together with a change that
    /// older versions cannot cope with.
    /// </summary>
    public const string MinimumAppVersion = "0.15.0";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Headers[HeaderName].ToString() is { Length: > 0 } appVersion
            && ReleaseVersion.IsNewer(MinimumAppVersion, appVersion))
        {
            await ErrorResponses.Create(StatusCodes.Status426UpgradeRequired, $"This version of the app is too old, at least {MinimumAppVersion} is needed").ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }
}
