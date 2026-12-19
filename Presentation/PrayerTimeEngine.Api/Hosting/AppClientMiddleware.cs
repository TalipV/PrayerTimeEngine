using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace PrayerTimeEngine.Api.Hosting;

/// <summary>
/// Simple checks against casual misuse, the same as in the Cloudflare Worker: the X-App-Key header and a
/// User-Agent of the app. Anyone who reads the app's public code can pass them.
/// </summary>
public partial class AppClientMiddleware(RequestDelegate next, IOptions<ApiOptions> options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        string? appKey = options.Value.AppKey;
        if (!string.IsNullOrEmpty(appKey) && context.Request.Path.StartsWithSegments("/v1"))
        {
            if (context.Request.Headers["X-App-Key"] != appKey)
            {
                await ErrorResponses.Create(StatusCodes.Status401Unauthorized, "Missing or wrong X-App-Key").ExecuteAsync(context).ConfigureAwait(false);
                return;
            }

            if (!AppUserAgentRegex().IsMatch(context.Request.Headers.UserAgent.ToString()))
            {
                await ErrorResponses.Create(StatusCodes.Status401Unauthorized, "Unknown client").ExecuteAsync(context).ConfigureAwait(false);
                return;
            }
        }

        await next(context).ConfigureAwait(false);
    }

    /// <summary>The app sends "PrayerTimeEngine/&lt;version&gt;".</summary>
    [GeneratedRegex(@"^PrayerTimeEngine/\d+(\.\d+)*")]
    private static partial Regex AppUserAgentRegex();
}
