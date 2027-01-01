using NodaTime;
using PrayerTimeEngine.Core.Data.EntityFramework;

namespace PrayerTimeEngine.Core.Domain.Models;

/// <summary>An answer of the app's API with prayer times, kept on the device so it is not asked for again.</summary>
public class BackendCacheEntry : IEntity
{
    public int ID { get; set; }
    public Instant? InsertInstant { get; set; }

    /// <summary>Identifies the request: everything the answer depends on.</summary>
    public required string RequestKey { get; set; }

    /// <summary>The answer as JSON.</summary>
    public required string Answer { get; set; }
}
