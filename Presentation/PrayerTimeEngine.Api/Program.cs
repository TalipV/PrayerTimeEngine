using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using PrayerTimeEngine.Api.Endpoints;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Application;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Data.EntityFramework;
using PrayerTimeEngine.Core.Infrastructure;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<ApiOptions>(builder.Configuration.GetSection(ApiOptions.SectionName));
ApiOptions apiOptions = builder.Configuration.GetSection(ApiOptions.SectionName).Get<ApiOptions>() ?? new ApiOptions();

// the engine, composed like in the app; only the place look ups go straight to LocationIQ
builder.Services.AddApplication();
builder.Services.AddInfrastructureWithLocationIQ(apiOptions.DatabasePath, ApiOptions.ReadLocationIQApiKey(builder.Configuration));
builder.Services.AddSingleton<ISystemInfoService, ServerSystemInfoService>();
builder.Services.AddSingleton<IPreferenceService, InMemoryPreferenceService>();

builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddExceptionHandler<ExternalServiceExceptionHandler>();
builder.Services.AddProblemDetails();

// cache times as in the Worker: places hardly change, the UTC offset changes with summer time. The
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

// requests per client IP and minute, like the Worker's rate limit
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        context.HttpContext.Response.Headers.RetryAfter = "60";
        return ValueTask.CompletedTask;
    };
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
app.UseMiddleware<AppClientMiddleware>();
app.UseRateLimiter();
app.UseOutputCache();

app.MapHealthChecks("/health").DisableRateLimiting();
app.MapPlaceEndpoints();
app.MapPrayerTimeEndpoints();

app.Logger.LogInformation(
    "PrayerTimeEngine API started (database {DatabasePath}, app key {AppKeyState}, Acaroglu {AcarogluState})",
    apiOptions.DatabasePath,
    string.IsNullOrEmpty(apiOptions.AppKey) ? "off" : "on",
    apiOptions.EnableAcaroglu ? "on" : "off");

await app.RunAsync().ConfigureAwait(false);

/// <summary>Entry point; public for the integration tests (WebApplicationFactory).</summary>
public partial class Program;
