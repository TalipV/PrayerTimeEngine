using NodaTime;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Domain;

namespace PrayerTimeEngine.Api.Hosting;

/// <summary>
/// Deletes the prayer times the providers cached in the server's database, once on start and then
/// daily. In the app <c>DynamicPrayerTimeProviderManager</c> does this, but the API calls the providers
/// directly, so without this job the tables would grow forever (Muwaqqit and Waqti store per
/// coordinate).
/// </summary>
public class CacheCleanupService(
        IServiceProvider serviceProvider,
        ISystemInfoService systemInfoService,
        ILogger<CacheCleanupService> logger
    ) : BackgroundService
{
    /// <summary>Same lifetime as in the app.</summary>
    public static readonly Duration CacheDataLifetime = Duration.FromDays(3);

    private static readonly TimeSpan s_interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(s_interval);
        do
        {
            await CleanUpAsync(stoppingToken).ConfigureAwait(false);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    internal async Task CleanUpAsync(CancellationToken cancellationToken)
    {
        Instant insertedBefore = systemInfoService.GetCurrentInstant() - CacheDataLifetime;

        using IServiceScope scope = serviceProvider.CreateScope();
        foreach (IPrayerTimeCacheCleaner cacheCleaner in scope.ServiceProvider.GetServices<IPrayerTimeCacheCleaner>())
        {
            try
            {
                await cacheCleaner.DeleteCacheDataAsync(insertedBefore, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogWarning(exception, "Cleaning the cache of {Cleaner} failed", cacheCleaner.GetType().Name);
            }
        }
    }
}
