using System.Collections.Concurrent;
using System.Globalization;
using NodaTime;
using PrayerTimeEngine.Core.Common;

namespace PrayerTimeEngine.Api.Hosting;

/// <summary>The server's clock and zone: UTC, independent of where the server stands.</summary>
public class ServerSystemInfoService : ISystemInfoService
{
    public Instant GetCurrentInstant() => SystemClock.Instance.GetCurrentInstant();

    public ZonedDateTime GetCurrentZonedDateTime() => GetCurrentInstant().InUtc();

    public DateTimeZone GetSystemTimeZone() => DateTimeZone.Utc;

    public CultureInfo GetSystemCulture() => CultureInfo.InvariantCulture;

    public ZonedDateTime? GetInCurrentZone(ZonedDateTime? zonedDateTime) => zonedDateTime?.ToInstant().InUtc();

    public ZonedDateTime GetInCurrentZone(ZonedDateTime zonedDateTime) => zonedDateTime.ToInstant().InUtc();
}

/// <summary>
/// Preferences of the app (device settings) have no meaning on the server; they only live as long as
/// the process.
/// </summary>
public class InMemoryPreferenceService : IPreferenceService
{
    private readonly ConcurrentDictionary<string, string> _values = new();
    private bool _doReset;

    public void SetDoReset() => _doReset = true;

    public bool CheckAndResetDoReset()
    {
        bool doReset = _doReset;
        _doReset = false;
        return doReset;
    }

    public string GetValue(string key, string defaultValue) => _values.GetValueOrDefault(key, defaultValue);

    public void SetValue(string key, string value) => _values[key] = value;
}
