namespace PrayerTimeEngine.Api.Hosting;

/// <summary>Settings of the API (section "Api", e.g. environment variable <c>Api__AdminPassword</c>).</summary>
public class ApiOptions
{
    public const string SectionName = "Api";

    /// <summary>Password of the admin page (<c>/admin</c>) for the access tokens; without it nobody can log in.</summary>
    public string? AdminPassword { get; set; }

    /// <summary>Requests per client IP and minute. One view of a day in the app takes up to about 15.</summary>
    public int RequestsPerMinute { get; set; } = 300;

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
