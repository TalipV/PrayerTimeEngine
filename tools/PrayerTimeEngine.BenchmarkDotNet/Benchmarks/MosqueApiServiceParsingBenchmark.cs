using BenchmarkDotNet.Attributes;
using NodaTime;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.Mawaqit.Interfaces;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.Mawaqit.Models.DTOs;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.MyMosq.Models.DTOs;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.MyMosq.Services;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.BenchmarkDotNet.Benchmarks;

/// <summary>
/// Reading the answers of the two mosque services (recorded Mawaqit page, recorded MyMosq WebSocket
/// messages), without the database: shows the memory one look up allocates.
/// </summary>
[Config(typeof(BenchmarkConfig))]
[MemoryDiagnoser(false)]
public class MosqueApiServiceParsingBenchmark
{
    private readonly IMawaqitApiService _mawaqitApiService = SubstitutionHelper.GetMockedMawaqitApiService();
    private readonly MyMosqApiService _myMosqApiService = SubstitutionHelper.GetMockedMyMosqApiService();

    [Benchmark]
    public async Task<MawaqitResponseDTO> MawaqitApiService_GetPrayerTimes()
    {
        return await _mawaqitApiService.GetPrayerTimesAsync("hamza-koln", default);
    }

    [Benchmark]
    public async Task<List<MyMosqPrayerTimesDTO>> MyMosqApiService_GetPrayerTimes()
    {
        return await _myMosqApiService.GetPrayerTimesAsync(new LocalDate(2024, 8, 30), "1239", default);
    }
}
