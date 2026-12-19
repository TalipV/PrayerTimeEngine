using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Infrastructure;
using PrayerTimeEngine.Core.Tests.Common;

namespace PrayerTimeEngine.Core.Tests.Live;

/// <summary>
/// Wires up the real Infrastructure adapters (incl. the HttpClient resilience pipeline the app uses),
/// so the live tests call the external APIs exactly like the app does. The database is never touched.
/// </summary>
public abstract class LiveApiTestBase : BaseTest
{
    /// <summary>
    /// The app's backend (Server/Api). Its address comes from the <c>BACKEND_BASE_URL</c>
    /// environment variable (repository variable in the live-api-tests workflow); without it the tests
    /// that go through the backend fail (see <see cref="RequireBackendBaseUrl"/>).
    /// </summary>
    protected static string? BackendBaseUrl { get; } =
        Environment.GetEnvironmentVariable("BACKEND_BASE_URL") is { Length: > 0 } url ? url : null;

    /// <summary>Fails the test with a clear message if the backend's address is not configured.</summary>
    protected static void RequireBackendBaseUrl()
    {
        BackendBaseUrl.Should().NotBeNull(
            "the place look ups run through the app's backend, whose address comes from the BACKEND_BASE_URL environment variable");
    }

    protected ServiceProvider ServiceProvider { get; } = CreateServiceProvider(serviceCollection =>
    {
        serviceCollection.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        serviceCollection.AddSingleton(Substitute.For<ISystemInfoService>());
        serviceCollection.AddInfrastructure(
            databasePath: ":memory:",
            backendBaseUrl: BackendBaseUrl ?? "http://backend.invalid/",
            backendApiKey: Environment.GetEnvironmentVariable("BACKEND_API_KEY") ?? "Sd-kyuTvn5WYfkOFFcFfwOhOTj3VWWvx"); // AppApiKeys.Backend
    });
}
