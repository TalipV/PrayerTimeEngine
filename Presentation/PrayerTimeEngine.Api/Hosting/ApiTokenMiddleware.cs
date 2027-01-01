namespace PrayerTimeEngine.Api.Hosting;

/// <summary>
/// Every request to an <see cref="ApiArea"/> needs a valid token of that area. It comes in the
/// header X-App-Key. (Not in Authorization:
/// the output cache skips requests with that header, and each would cost LocationIQ quota.)
/// </summary>
public class ApiTokenMiddleware(RequestDelegate next, ApiTokenStore tokenStore)
{
    public const string HeaderName = "X-App-Key";

    public async Task InvokeAsync(HttpContext context)
    {
        ApiArea? area = ApiArea.All.FirstOrDefault(area => context.Request.Path.StartsWithSegments(area.PathPrefix));
        if (area is not null && !tokenStore.IsValid(area, context.Request.Headers[HeaderName]))
        {
            await ErrorResponses.Create(StatusCodes.Status401Unauthorized, $"Missing, expired or disabled token ({HeaderName})").ExecuteAsync(context).ConfigureAwait(false);
            return;
        }

        await next(context).ConfigureAwait(false);
    }
}
