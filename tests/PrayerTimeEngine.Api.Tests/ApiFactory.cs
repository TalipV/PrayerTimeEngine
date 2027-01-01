using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ;

namespace PrayerTimeEngine.Api.Tests;

/// <summary>
/// The API in memory with its real pipeline (token check, rate limit, cache, error handling); only
/// LocationIQ and, where a test needs it, the prayer time providers are replaced.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    public const string AdminPassword = "test-admin-password";

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"pte-api-tests-{Guid.NewGuid():N}.db");

    public ILocationIQApiClient LocationIQ { get; } = Substitute.For<ILocationIQApiClient>();

    public IDynamicPrayerTimeProviderFactory? DynamicProviders { get; set; }

    public IMosquePrayerTimeProviderFactory? MosqueProviders { get; set; }

    public int RequestsPerMinute { get; set; } = 1_000;

    public bool EnableAcaroglu { get; set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("LocationIQ:ApiKey", "test-locationiq-key");
        builder.UseSetting("Api:AdminPassword", AdminPassword);
        builder.UseSetting("Api:DatabasePath", _databasePath);
        builder.UseSetting("Api:RequestsPerMinute", RequestsPerMinute.ToString(System.Globalization.CultureInfo.InvariantCulture));
        builder.UseSetting("Api:EnableAcaroglu", EnableAcaroglu.ToString());

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<ILocationIQApiClient>();
            services.AddSingleton(LocationIQ);

            if (DynamicProviders is not null)
            {
                services.RemoveAll<IDynamicPrayerTimeProviderFactory>();
                services.AddSingleton(DynamicProviders);
            }

            if (MosqueProviders is not null)
            {
                services.RemoveAll<IMosquePrayerTimeProviderFactory>();
                services.AddSingleton(MosqueProviders);
            }
        });
    }

    public string NotesPath => Path.ChangeExtension(_databasePath, ".notes.txt");

    public ApiTokenStore Tokens => Services.GetRequiredService<ApiTokenStore>();

    /// <summary>A client with a valid token.</summary>
    public HttpClient CreateAppClient()
    {
        HttpClient client = CreateClient();
        client.DefaultRequestHeaders.Add(ApiTokenMiddleware.HeaderName, Tokens.Create(ApiArea.PrayerTimeEngine, "test", validUntil: null));
        return client;
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
        File.Delete(Path.ChangeExtension(_databasePath, ".tokens.json"));
        File.Delete(NotesPath);
    }
}
