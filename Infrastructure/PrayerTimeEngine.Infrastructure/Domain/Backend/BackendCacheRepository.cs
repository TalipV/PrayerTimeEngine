using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.EntityFrameworkCore;
using NodaTime;
using PrayerTimeEngine.Core.Data.EntityFramework;
using PrayerTimeEngine.Core.Domain.Models;

namespace PrayerTimeEngine.Core.Domain.Backend;

/// <summary>The answers of the API on this device: what was fetched once is there without a connection, too.</summary>
internal sealed class BackendCacheRepository(IDbContextFactory<AppDbContext> dbContextFactory) : IPrayerTimeCacheCleaner
{
    public async Task<T> GetOrFetchAsync<T>(string requestKey, JsonTypeInfo<T> typeInfo, Func<Task<T>> fetch, CancellationToken cancellationToken)
    {
        using (AppDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            string? answer = await dbContext.BackendCacheEntries.AsNoTracking()
                .Where(x => x.RequestKey == requestKey)
                .Select(x => x.Answer)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (answer is not null)
            {
                return JsonSerializer.Deserialize(answer, typeInfo)!;
            }
        }

        T fetched = await fetch().ConfigureAwait(false);

        using (AppDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false))
        {
            dbContext.BackendCacheEntries.Add(new BackendCacheEntry { RequestKey = requestKey, Answer = JsonSerializer.Serialize(fetched, typeInfo) });
            await dbContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return fetched;
    }

    public async Task DeleteAllAsync(CancellationToken cancellationToken)
    {
        using AppDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await dbContext.BackendCacheEntries.ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }

    public async Task DeleteCacheDataAsync(Instant insertedBefore, CancellationToken cancellationToken)
    {
        using AppDbContext dbContext = await dbContextFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
        await dbContext.BackendCacheEntries
            .Where(x => x.InsertInstant == null || x.InsertInstant < insertedBefore)
            .ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false);
    }
}
