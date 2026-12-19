namespace PrayerTimeEngine.Api.Hosting;

/// <summary>Settings of the API (section "Api", e.g. environment variable <c>Api__AppKey</c>).</summary>
public class ApiOptions
{
    public const string SectionName = "Api";

    /// <summary>
    /// If set, every request must send it as X-App-Key together with a PrayerTimeEngine User-Agent, as
    /// with the Cloudflare Worker. The app sends <c>AppApiKeys.Backend</c>.
    /// </summary>
    public string? AppKey { get; set; }

    /// <summary>Requests per client IP and minute.</summary>
    public int RequestsPerMinute { get; set; } = 60;

    /// <summary>
    /// The Acaroğlu provider is locked behind a password in the app; the API offers it only if this is
    /// switched on.
    /// </summary>
    public bool EnableAcaroglu { get; set; }

    /// <summary>Path of the SQLite database that caches the providers' location data and times.</summary>
    public string DatabasePath { get; set; } = "prayertimeengine-api.db";

    /// <summary>The LocationIQ key (section "LocationIQ", e.g. <c>LocationIQ__ApiKey</c>).</summary>
    public static string ReadLocationIQApiKey(IConfiguration configuration)
    {
        return configuration["LocationIQ:ApiKey"] is { Length: > 0 } key
            ? key
            : throw new InvalidOperationException("LocationIQ:ApiKey is not configured (environment variable LocationIQ__ApiKey)");
    }
}
