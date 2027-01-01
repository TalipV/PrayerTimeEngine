using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Infrastructure;
using PrayerTimeEngine.Core.Tests.Common;

namespace PrayerTimeEngine.Core.Tests.Live;

/// <summary>
/// Wires up the real Infrastructure adapters (incl. the HttpClient resilience pipeline the server uses),
/// so the live tests call the external APIs exactly like the server does. The database is never touched.
/// </summary>
public abstract class LiveApiTestBase : BaseTest
{
    /// <summary>
    /// The LocationIQ key comes from the environment variable <c>LOCATIONIQ_API_KEY</c> (repository secret
    /// in the live-api-tests workflow); without it the tests that need it fail.
    /// </summary>
    private static readonly string? s_locationIQApiKey = Environment.GetEnvironmentVariable("LOCATIONIQ_API_KEY");

    /// <summary>Fails the test with a clear message if the LocationIQ key is not configured.</summary>
    protected static void RequireLocationIQApiKey()
    {
        s_locationIQApiKey.Should().NotBeNullOrEmpty("the key comes from the LOCATIONIQ_API_KEY environment variable");
    }

    protected ServiceProvider ServiceProvider { get; } = CreateServiceProvider(serviceCollection =>
    {
        serviceCollection.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        serviceCollection.AddSingleton(Substitute.For<ISystemInfoService>());
        serviceCollection.AddInfrastructureWithLocationIQ(databasePath: ":memory:", s_locationIQApiKey ?? "");
    });
}
