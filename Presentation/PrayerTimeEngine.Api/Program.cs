using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using PrayerTimeEngine.Api.Contracts;
using PrayerTimeEngine.Api.Endpoints;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Api.Pages.Admin;
using PrayerTimeEngine.Core.Application;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Data.EntityFramework;
using PrayerTimeEngine.Core.Infrastructure;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ApiOptions>(builder.Configuration.GetSection(ApiOptions.SectionName));
ApiOptions apiOptions = builder.Configuration.GetSection(ApiOptions.SectionName).Get<ApiOptions>() ?? new ApiOptions();

// the whole engine: the app only asks this API, the external services are asked from here
builder.Services.AddApplication();
builder.Services.AddPrayerTimeProviders();
builder.Services.AddInfrastructureWithLocationIQ(apiOptions.DatabasePath, ApiOptions.ReadLocationIQApiKey(builder.Configuration));
builder.Services.AddSingleton<ISystemInfoService, ServerSystemInfoService>();
builder.Services.AddSingleton<IPreferenceService, InMemoryPreferenceService>();

// access tokens of the API and the admin page that manages them
builder.Services.AddSingleton(services => new ApiTokenStore(
    services.GetRequiredService<ISystemInfoService>(), Path.ChangeExtension(apiOptions.DatabasePath, ".tokens.json")));
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin");
    options.Conventions.AllowAnonymousToPage("/Admin/Login");
});
builder.Services.AddAuthorization();
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
{
    options.LoginPath = "/admin/login";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.Cookie.SameSite = SameSiteMode.Strict;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
});

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddExceptionHandler<ExternalServiceExceptionHandler>();
builder.Services.AddProblemDetails();

// places hardly change, the UTC offset changes with summer time. The
// cache stays small on purpose (memory of a small server); city outlines are not cached at all: they
// are large, and the app asks for the outline of a place only once and stores what it needs of it.
builder.Services.AddOutputCache(options =>
{
    options.SizeLimit = 16 * 1024 * 1024;
    options.MaximumBodySize = 256 * 1024;
    options.AddPolicy(PlaceEndpoints.SearchCachePolicy, policy => policy.Expire(TimeSpan.FromDays(7)).SetVaryByQuery("q", "lang"));
    options.AddPolicy(PlaceEndpoints.ReverseCachePolicy, policy => policy.Expire(TimeSpan.FromDays(30)).SetVaryByQuery("lat", "lon", "osmId", "lang"));
    options.AddPolicy(PlaceEndpoints.TimezoneCachePolicy, policy => policy.Expire(TimeSpan.FromHours(6)).SetVaryByQuery("lat", "lon"));
});

// the providers' cached times in the database are deleted after a few days, as in the app
builder.Services.AddHostedService<CacheCleanupService>();

// requests per client IP and minute
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        return ValueTask.CompletedTask;
    };
    options.AddPolicy(LoginModel.RateLimitPolicy, context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = apiOptions.RequestsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            }));
});

// behind a reverse proxy (Caddy) on the same machine or in the same container network: the client's
// address comes from X-Forwarded-For, which is trusted only from private networks
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));
    options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));
});

builder.Services.AddHealthChecks();

WebApplication app = builder.Build();

// the server's own database (caches of the providers), created or migrated on start like in the app
using (AppDbContext dbContext = await app.Services.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContextAsync().ConfigureAwait(false))
{
    await dbContext.Database.MigrateAsync().ConfigureAwait(false);
}

app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseMiddleware<ApiTokenMiddleware>();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapHealthChecks("/health").DisableRateLimiting();
// for the app at its start: is its token valid, is it recent enough, are its stored times still current
app.MapGet("/v1/access", () => new AccessResponse(ServerVersion.Current));
app.MapPlaceEndpoints();
app.MapPrayerTimeEndpoints();
app.MapRazorPages();

app.Logger.LogInformation(
    "PrayerTimeEngine API started (database {DatabasePath}, admin page {AdminState}, Acaroglu {AcarogluState})",
    apiOptions.DatabasePath,
    string.IsNullOrEmpty(apiOptions.AdminPassword) ? "off" : "on",
    apiOptions.EnableAcaroglu ? "on" : "off");

await app.RunAsync().ConfigureAwait(false);

/// <summary>Entry point; public for the integration tests (WebApplicationFactory).</summary>
public partial class Program;
