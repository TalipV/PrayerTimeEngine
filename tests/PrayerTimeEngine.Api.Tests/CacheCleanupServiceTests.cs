using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NodaTime;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Domain;

namespace PrayerTimeEngine.Api.Tests;

public class CacheCleanupServiceTests
{
    [Fact]
    public async Task CleanUpAsync_TwoCleanersOneFails_BothAskedToDeleteWhatIsOlderThanThreeDays()
    {
        // ARRANGE
        var now = Instant.FromUtc(2026, 12, 19, 12, 0);
        ISystemInfoService systemInfo = Substitute.For<ISystemInfoService>();
        systemInfo.GetCurrentInstant().Returns(now);

        IPrayerTimeCacheCleaner failing = Substitute.For<IPrayerTimeCacheCleaner>();
        failing.DeleteCacheDataAsync(default, default).ThrowsAsyncForAnyArgs(new InvalidOperationException("locked"));
        IPrayerTimeCacheCleaner working = Substitute.For<IPrayerTimeCacheCleaner>();

        ServiceProvider services = new ServiceCollection()
            .AddSingleton(failing)
            .AddSingleton(working)
            .BuildServiceProvider();

        var service = new CacheCleanupService(services, systemInfo, NullLogger<CacheCleanupService>.Instance);

        // ACT
        await service.CleanUpAsync(default);

        // ASSERT
        Instant expected = now - Duration.FromDays(3);
        await failing.Received(1).DeleteCacheDataAsync(expected, Arg.Any<CancellationToken>());
        await working.Received(1).DeleteCacheDataAsync(expected, Arg.Any<CancellationToken>());
    }
}
