using System.Net;
using NodaTime;
using NodaTime.Text;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers;

namespace PrayerTimeEngine.Core.Domain.Backend;

/// <summary>The app's side of a mosque provider: the API asks Mawaqit or MyMosq.</summary>
internal sealed class BackendMosquePrayerTimeProvider(
        EMosquePrayerTimeProviderType providerType,
        IBackendApiClient backendApiClient,
        BackendCacheRepository cache
    ) : IMosquePrayerTimeProvider
{
    private static readonly LocalTimePattern s_timePattern = LocalTimePattern.CreateWithInvariantCulture("HH:mm");

    public async Task<IMosqueDailyPrayerTimes> GetPrayerTimesAsync(LocalDate date, string externalID, CancellationToken cancellationToken)
    {
        string provider = providerType.ToString();
        string dateText = LocalDatePattern.Iso.Format(date);

        try
        {
            BackendMosqueTimesDTO answer = await cache.GetOrFetchAsync(
                $"{provider}/{externalID}/{dateText}",
                RefitJsonContext.Default.BackendMosqueTimesDTO,
                () => backendApiClient.GetMosquePrayerTimesAsync(provider, externalID, dateText, cancellationToken),
                cancellationToken).ConfigureAwait(false);

            return new MosqueDailyPrayerTimes(answer);
        }
        catch (ExternalServiceException exception) when (exception.HttpStatusCode == (int)HttpStatusCode.NotFound)
        {
            throw new PrayerTimesNotAvailableForDateException(date, provider);
        }
    }

    public async Task<bool> ValidateData(string externalID, CancellationToken cancellationToken)
    {
        return await GetMosqueIdentityAsync(externalID, cancellationToken).ConfigureAwait(false) is not null;
    }

    public async Task<MosqueIdentity?> GetMosqueIdentityAsync(string externalID, CancellationToken cancellationToken)
    {
        try
        {
            BackendMosqueDTO mosque = await backendApiClient.GetMosqueAsync(providerType.ToString(), externalID, cancellationToken).ConfigureAwait(false);
            return new MosqueIdentity(mosque.ExternalId, mosque.Name);
        }
        catch (ExternalServiceException exception) when (exception.HttpStatusCode == (int)HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    private sealed class MosqueDailyPrayerTimes(BackendMosqueTimesDTO times) : IMosqueDailyPrayerTimes
    {
        public string ExternalID => times.ExternalId;
        public Instant? InsertInstant => null;
        public LocalDate Date { get; } = LocalDatePattern.Iso.Parse(times.Date).GetValueOrThrow();

        public LocalTime? Fajr { get; } = Parse(times.Fajr);
        public LocalTime? Shuruq { get; } = Parse(times.Shuruq);
        public LocalTime? Dhuhr { get; } = Parse(times.Dhuhr);
        public LocalTime? Asr { get; } = Parse(times.Asr);
        public LocalTime? Maghrib { get; } = Parse(times.Maghrib);
        public LocalTime? Isha { get; } = Parse(times.Isha);

        public LocalTime? Jumuah { get; } = Parse(times.Jumuah);
        public LocalTime? Jumuah2 { get; } = Parse(times.Jumuah2);

        public LocalTime? FajrCongregation { get; } = Parse(times.FajrCongregation);
        public LocalTime? DhuhrCongregation { get; } = Parse(times.DhuhrCongregation);
        public LocalTime? AsrCongregation { get; } = Parse(times.AsrCongregation);
        public LocalTime? MaghribCongregation { get; } = Parse(times.MaghribCongregation);
        public LocalTime? IshaCongregation { get; } = Parse(times.IshaCongregation);

        private static LocalTime? Parse(string? time) => time is null ? null : s_timePattern.Parse(time).GetValueOrThrow();
    }
}

internal sealed class BackendMosquePrayerTimeProviderFactory(
        IBackendApiClient backendApiClient,
        BackendCacheRepository cache
    ) : IMosquePrayerTimeProviderFactory
{
    public IMosquePrayerTimeProvider GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(EMosquePrayerTimeProviderType source)
    {
        return new BackendMosquePrayerTimeProvider(source, backendApiClient, cache);
    }
}
