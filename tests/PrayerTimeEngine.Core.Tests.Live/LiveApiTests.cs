using Microsoft.Extensions.DependencyInjection;
using NodaTime;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Semerkand.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Semerkand.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Waqti.Models.DTOs;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.Mawaqit.Interfaces;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers.Mawaqit.Models.DTOs;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;

namespace PrayerTimeEngine.Core.Tests.Live;

// Deliberately simple smoke tests against the real external APIs: they only check that each API
// answers and the answer still roughly has the expected shape. They run nightly (see the
// live-api-tests workflow) so an outage or a breaking change is noticed before the app needs
// the next day's data. MyMosq has its own, older tests in MyMosqLiveApiTests.
public class LiveApiTests : LiveApiTestBase
{
    private static readonly LocalDate s_today = SystemClock.Instance.GetCurrentInstant().InUtc().Date;

    [Fact]
    public async Task Fazilet_GetTimesForInnsbruck_ContainsTodayAndTomorrow()
    {
        // ARRANGE
        IFaziletApiService apiService = ServiceProvider.GetRequiredService<IFaziletApiService>();

        // ACT
        FaziletGetCountriesResponseDTO countries = await apiService.GetCountries(default);
        FaziletCountryResponseDTO austria = countries.Countries.Single(x => x.Name == "Avusturya");
        List<FaziletCityResponseDTO> cities = await apiService.GetCitiesByCountryID(austria.ID, default);
        FaziletCityResponseDTO innsbruck = cities.Single(x => x.Name == "Innsbruck");
        FaziletGetTimesByCityIDResponseDTO times = await apiService.GetTimesByCityID(innsbruck.ID, s_today, default);

        // ASSERT
        times.Timezone.Should().NotBeNull();
        times.PrayerTimes.Select(x => x.Date).Should().Contain([s_today, s_today.PlusDays(1)]);
    }

    [Fact]
    public async Task Semerkand_GetTimesForInnsbruck_ContainsToday()
    {
        // ARRANGE
        ISemerkandApiService apiService = ServiceProvider.GetRequiredService<ISemerkandApiService>();

        // ACT
        List<SemerkandCountryResponseDTO> countries = await apiService.GetCountries(default);
        SemerkandCountryResponseDTO austria = countries.Single(x => x.Name == "Avusturya");
        List<SemerkandCityResponseDTO> cities = await apiService.GetCitiesByCountryID(austria.ID, default);
        SemerkandCityResponseDTO innsbruck = cities.Single(x => x.Name == "Innsbruck");
        List<SemerkandPrayerTimesResponseDTO> times = await apiService.GetTimesByCityID(s_today.Year, innsbruck.ID, default);

        // ASSERT
        SemerkandPrayerTimesResponseDTO todaysTimes = times.Single(x => x.DayOfYear == s_today.DayOfYear);
        todaysTimes.Fajr.Should().NotBeNull();
        todaysTimes.Maghrib.Should().NotBeNull();
    }

    [Fact]
    public async Task Muwaqqit_GetTimesForInnsbruck_ReturnsTimes()
    {
        // ARRANGE
        IMuwaqqitApiService apiService = ServiceProvider.GetRequiredService<IMuwaqqitApiService>();

        // ACT
        MuwaqqitPrayerTimesResponseDTO times = await apiService.GetPrayerTimesAsync(
            date: s_today.ToString("yyyy-MM-dd", null),
            longitude: 11.4041024M,
            latitude: 47.2692124M,
            timezone: "Europe/Vienna",
            fajrDegree: -12,
            asrKarahaDegree: 4.5,
            ishtibakDegree: -8,
            ishaDegree: -15.5,
            cancellationToken: default);

        // ASSERT
        times.Fajr.Should().NotBeNull();
        times.Dhuhr.Should().NotBeNull();
        times.Fajr.Value.Date.Should().Be(s_today);
    }

    [Fact]
    public async Task Waqti_GetTimesForInnsbruck_ReturnsWholeMonthWithToday()
    {
        // ARRANGE
        IWaqtiApiService apiService = ServiceProvider.GetRequiredService<IWaqtiApiService>();

        // ACT
        List<WaqtiDailyPrayerTimesResponseDTO> times = await apiService.GetMonthPrayerTimesAsync(
            new WaqtiMonthPrayerTimesRequestDTO
            {
                Latitude = 47.2692124M,
                Longitude = 11.4041024M,
                Elevation = 0,
                Timezone = "Europe/Vienna",
                Year = s_today.Year,
                Month = s_today.Month,
                Method = WaqtiMethods.DEFAULT_METHOD,
            },
            cancellationToken: default);

        // ASSERT
        times.Should().HaveCount(CalendarSystem.Iso.GetDaysInMonth(s_today.Year, s_today.Month));
        WaqtiDailyPrayerTimesResponseDTO today = times.Single(x => x.Date == s_today);
        today.Method.Should().Be(WaqtiMethods.DEFAULT_METHOD);
        today.Fajr.Should().NotBeNull();
        today.Fajr!.Instant.Should().NotBeNull();
        today.Dhuhr.Should().NotBeNull();
        today.Dhuhr!.Instant.Should().NotBeNull();
        today.Ishaa.Should().NotBeNull();
        today.Ishaa!.Instant.Should().NotBeNull();
    }

    [Fact]
    public async Task Waqti_GetTimesWithAngleOverridesForInnsbruck_ReturnsExactTimesOfTheAngles()
    {
        // ARRANGE
        IWaqtiApiService apiService = ServiceProvider.GetRequiredService<IWaqtiApiService>();

        // ACT (the overrides the app uses for Ghalas and Ishtibak)
        List<WaqtiDailyPrayerTimesResponseDTO> times = await apiService.GetMonthPrayerTimesAsync(
            new WaqtiMonthPrayerTimesRequestDTO
            {
                Latitude = 47.2692124M,
                Longitude = 11.4041024M,
                Elevation = 0,
                Timezone = "Europe/Vienna",
                Year = s_today.Year,
                Month = s_today.Month,
                Method = WaqtiMethods.DEFAULT_METHOD,
                Overrides = new WaqtiOverridesRequestDTO { FajrAngle = 7.5, IshaaAngle = 10 },
            },
            cancellationToken: default);

        // ASSERT
        WaqtiDailyPrayerTimesResponseDTO today = times.Single(x => x.Date == s_today);
        today.Fajr.Should().NotBeNull();
        today.Fajr!.GetRawInstantIfValid().Should().NotBeNull();
        today.Ishaa.Should().NotBeNull();
        today.Ishaa!.GetRawInstantIfValid().Should().NotBeNull();
    }

    // Since 2026-12-11 Mawaqit ships the prayer time data of more and more mosques only as an encoded
    // "screen-payload" (also in the mobile view), and its API is private. The test fails until there
    // is a sanctioned way to get the data again.
    [Fact(Skip = "Mawaqit no longer offers the prayer time data readably (encoded screen-payload since 2026-12-11)")]
    public async Task Mawaqit_GetTimesForHamzaMosque_ReturnsTimes()
    {
        // ARRANGE
        IMawaqitApiService apiService = ServiceProvider.GetRequiredService<IMawaqitApiService>();

        // ACT
        MawaqitResponseDTO response = await apiService.GetPrayerTimesAsync("hamza-koln", default);

        // ASSERT
        response.TimeZone.Should().NotBeNullOrWhiteSpace();
        response.PrayerTimeDays.Should().NotBeEmpty();
    }

    /// <summary>The app depends entirely on this server.</summary>
    [Fact]
    public async Task OwnServer_Health_Answers()
    {
        // ARRANGE
        using var httpClient = new HttpClient();

        // ACT
        string answer = await httpClient.GetStringAsync("https://api.shafii-madhhab.de/health");

        // ASSERT
        answer.Should().Be("Healthy");
    }

    [Fact]
    public async Task PlaceApi_SearchInnsbruck_FindsPlaceWithTimezone()
    {
        // ARRANGE
        RequireLocationIQApiKey();

        IPlaceService placeService = ServiceProvider.GetRequiredService<IPlaceService>();

        // ACT
        List<BasicPlaceInfo> places = await placeService.SearchPlacesAsync("Innsbruck", "de", default);
        ProfilePlaceInfo placeWithTimezone = await placeService.GetTimezoneInfo(places.First(), default);

        // ASSERT
        places.Should().NotBeEmpty();
        placeWithTimezone.TimezoneInfo.Should().NotBeNull();
    }

    [Fact]
    public async Task Acaroglu_GetCityOutlineForBerlin_FindsBorderAndHeights()
    {
        // ARRANGE
        RequireLocationIQApiKey();

        IAcarogluGeometryService geometryService = ServiceProvider.GetRequiredService<IAcarogluGeometryService>();
        var redCityHall = new BasicPlaceInfo
        {
            Latitude = 52.51861M,
            Longitude = 13.40833M,
            InfoLanguageCode = "de",
            Country = "Deutschland",
            City = "Berlin",
            CityDistrict = "",
            PostCode = "",
            Street = "",
        };

        // ACT
        AcarogluCityOutline outline = await geometryService.GetCityOutlineAsync(redCityHall, default);

        // ASSERT
        // the dissertation (Eq. 4.91 to 4.99, with findings F-01 and F-10) has 52.338 to 52.675 N,
        // 13.088 to 13.761 E and 117.6 m above a horizon at sea level
        outline.HasOutline.Should().BeTrue();
        outline.HasElevations.Should().BeTrue();
        outline.Geometry.SouthernmostLatitude.Should().BeApproximately(52.338, 0.01);
        outline.Geometry.NorthernmostLatitude.Should().BeApproximately(52.675, 0.01);
        outline.Geometry.WesternmostLongitude.Should().BeApproximately(13.088, 0.01);
        outline.Geometry.EasternmostLongitude.Should().BeApproximately(13.761, 0.01);
        outline.Geometry.HighestElevation.Should().BeInRange(110, 120);
        outline.Geometry.HorizonElevation.Should().BeInRange(0, 40);
    }
}
