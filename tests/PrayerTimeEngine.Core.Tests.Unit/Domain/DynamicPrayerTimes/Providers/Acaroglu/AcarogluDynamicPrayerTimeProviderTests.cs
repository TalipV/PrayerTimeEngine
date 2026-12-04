using NodaTime;
using NSubstitute;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.DynamicPrayerTimes.Providers.Acaroglu;

public class AcarogluDynamicPrayerTimeProviderTests
{
    private readonly IAcarogluGeometryService _geometryServiceMock = Substitute.For<IAcarogluGeometryService>();
    private readonly AcarogluDynamicPrayerTimeProvider _provider;

    // Berlin as in the dissertation (see AcarogluCalculatorTests)
    private static readonly AcarogluLocationData s_berlin = new()
    {
        SouthernmostLatitude = 52.0 + (20.0 / 60.0) + (17.68 / 3600.0),
        NorthernmostLatitude = 52.0 + (40.0 / 60.0) + (31.83 / 3600.0),
        WesternmostLongitude = 13.0 + (5.0 / 60.0) + (18.04 / 3600.0),
        EasternmostLongitude = 13.0 + (45.0 / 60.0) + (40.18 / 3600.0),
        HighestElevation = 117.6,
        HorizonElevation = 0.0,
        TimezoneName = "Europe/Berlin",
        HasOutline = true,
        HasElevations = true,
    };

    private static readonly ZonedDateTime s_date =
        new LocalDate(2024, 9, 16).AtStartOfDayInZone(TestDataHelper.EUROPE_BERLIN_TIME_ZONE);

    public AcarogluDynamicPrayerTimeProviderTests()
    {
        _provider = new AcarogluDynamicPrayerTimeProvider(_geometryServiceMock);
    }

    #region GetPrayerTimesAsync

    [Fact]
    public async Task GetPrayerTimesAsync_ShafiiConfigurations_ReturnsTimesOfTable6_2()
    {
        // ARRANGE
        List<GenericSettingConfiguration> configurations =
        [
            CreateConfiguration(ETimeType.FajrStart),
            CreateConfiguration(ETimeType.FajrGhalas),
            CreateConfiguration(ETimeType.FajrEnd),
            CreateConfiguration(ETimeType.DuhaStart),
            CreateConfiguration(ETimeType.DhuhrStart),
            CreateConfiguration(ETimeType.DhuhrEnd),
            CreateConfiguration(ETimeType.AsrStart),
            CreateConfiguration(ETimeType.AsrMithlayn),
            CreateConfiguration(ETimeType.AsrKaraha),
            CreateConfiguration(ETimeType.AsrEnd),
            CreateConfiguration(ETimeType.MaghribStart),
            CreateConfiguration(ETimeType.MaghribIshtibak),
            CreateConfiguration(ETimeType.MaghribEnd),
            CreateConfiguration(ETimeType.IshaStart),
        ];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);

        // ASSERT
        times.Should().BeEquivalentTo(new Dictionary<ETimeType, string>
        {
            [ETimeType.FajrStart] = "16 04:46",
            [ETimeType.FajrGhalas] = "16 05:41",
            [ETimeType.FajrEnd] = "16 06:41",
            [ETimeType.DuhaStart] = "16 07:20",
            [ETimeType.DhuhrStart] = "16 13:09",
            [ETimeType.DhuhrEnd] = "16 16:30",
            [ETimeType.AsrStart] = "16 16:30",
            [ETimeType.AsrMithlayn] = "16 17:21",
            [ETimeType.AsrKaraha] = "16 18:41",
            [ETimeType.AsrEnd] = "16 19:25",
            [ETimeType.MaghribStart] = "16 19:25",
            [ETimeType.MaghribIshtibak] = "16 20:19",
            [ETimeType.MaghribEnd] = "16 21:16",
            [ETimeType.IshaStart] = "16 21:16",
        });
    }

    [Fact]
    public async Task GetPrayerTimesAsync_FajrStartWithEarliestExtreme_IsImsak()
    {
        // ARRANGE
        // al-imsāk has no time of its own: it is the earliest break of dawn (04:29 in Table 6.2)
        List<GenericSettingConfiguration> configurations =
        [
            new AcarogluCalculationConfiguration
            {
                TimeType = ETimeType.FajrStart,
                Version = EAcarogluAlgorithmVersion.Dissertation,
                HighLatitudeMethod = EAcarogluHighLatitudeMethod.InikasAlFusul,
                ExtremeTime = EAcarogluExtremeTime.Earliest,
            },
        ];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);

        // ASSERT
        times.Should().BeEquivalentTo(new Dictionary<ETimeType, string> { [ETimeType.FajrStart] = "16 04:29" });
    }

    [Fact]
    public async Task GetPrayerTimesAsync_Abyad_UsesSecondIshaAndLeavesTheOtherTimes()
    {
        // ARRANGE
        List<GenericSettingConfiguration> configurations =
        [
            // the afternoon prayer always begins with the shadow of once the length (D-033)
            CreateConfiguration(ETimeType.DhuhrEnd, EAcarogluTwilight.Abyad),
            CreateConfiguration(ETimeType.AsrStart, EAcarogluTwilight.Abyad),
            CreateConfiguration(ETimeType.AsrMithlayn),
            CreateConfiguration(ETimeType.MaghribEnd),
            CreateConfiguration(ETimeType.IshaStart, EAcarogluTwilight.Abyad),
            CreateConfiguration(ETimeType.MaghribStart, EAcarogluTwilight.Abyad),
        ];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);

        // ASSERT
        times.Should().BeEquivalentTo(new Dictionary<ETimeType, string>
        {
            [ETimeType.DhuhrEnd] = "16 16:30",
            [ETimeType.AsrStart] = "16 16:30",
            [ETimeType.AsrMithlayn] = "16 17:21",
            [ETimeType.MaghribEnd] = "16 21:16",
            [ETimeType.IshaStart] = "16 21:31",
            [ETimeType.MaghribStart] = "16 19:25",
        });
    }

    [Fact]
    public async Task GetPrayerTimesAsync_IshaEnd_IsImsakOfTheFollowingDay()
    {
        // ARRANGE
        List<GenericSettingConfiguration> configurations = [CreateConfiguration(ETimeType.IshaEnd)];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);

        // ASSERT
        // al-imsāk of 17 September 2024 in Table B.1
        times.Should().BeEquivalentTo(new Dictionary<ETimeType, string> { [ETimeType.IshaEnd] = "17 04:31" });
    }

    [Fact]
    public void GetUnsupportedTimeTypes_Always_IsEmpty()
    {
        // ACT & ASSERT
        _provider.GetUnsupportedTimeTypes().Should().BeEmpty();
    }

    // the settings only offer a source for a time that names it in its attribute
    [Fact]
    public void TimeTypeCompatibleSources_EveryTimeTheProviderCalculates_OffersIt()
    {
        // ARRANGE
        var timeTypeAttributeService = new PrayerTimeEngine.Core.Domain.TimeTypeAttributeService();

        // ACT
        List<ETimeType> calculatedTimeTypes =
            [.. Enum.GetValues<ETimeType>().Where(x => AcarogluDynamicPrayerTimeProvider.GetPhenomenon(x) is not null)];

        // more than the calculated ones: times the app derives itself name the source too
        List<ETimeType> offeredTimeTypes =
            [.. timeTypeAttributeService.TimeTypeCompatibleSources
                .Where(x => x.Value.Contains(EDynamicPrayerTimeProviderType.Acaroglu))
                .Select(x => x.Key)];

        // ASSERT
        calculatedTimeTypes.Should().Contain([ETimeType.FajrKaraha, ETimeType.QiblaTime]);
        offeredTimeTypes.Should().Contain(calculatedTimeTypes);
    }

    [Fact]
    public async Task GetPrayerTimesAsync_FajrKaraha_UsesTheDegreeOfItsConfiguration()
    {
        // ARRANGE
        // the degree of al-isfār must give the time of al-isfār: 05:41 in Table 6.2
        List<GenericSettingConfiguration> configurations =
        [
            new AcarogluCalculationConfiguration
            {
                TimeType = ETimeType.FajrKaraha,
                Version = EAcarogluAlgorithmVersion.Dissertation,
                HighLatitudeMethod = EAcarogluHighLatitudeMethod.InikasAlFusul,
                Degree = -10.0,
            },
            CreateConfiguration(ETimeType.FajrGhalas),
            CreateConfiguration(ETimeType.FajrEnd),
        ];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);
        Dictionary<ETimeType, string> withDefaultDegree = await GetTimes([CreateConfiguration(ETimeType.FajrKaraha)]);

        // ASSERT
        times[ETimeType.FajrKaraha].Should().Be("16 05:41");
        times[ETimeType.FajrGhalas].Should().Be("16 05:41");

        // the default of -4° lies between al-isfār and sunrise
        string.CompareOrdinal(withDefaultDegree[ETimeType.FajrKaraha], times[ETimeType.FajrGhalas]).Should().BePositive();
        string.CompareOrdinal(withDefaultDegree[ETimeType.FajrKaraha], times[ETimeType.FajrEnd]).Should().BeNegative();
    }

    [Fact]
    public async Task GetPrayerTimesAsync_QiblaTime_IsBetweenSunriseAndNoonInBerlin()
    {
        // ARRANGE
        List<GenericSettingConfiguration> configurations =
        [
            CreateConfiguration(ETimeType.FajrEnd),
            CreateConfiguration(ETimeType.QiblaTime),
            CreateConfiguration(ETimeType.DhuhrStart),
        ];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);

        // ASSERT
        // the Kaaba lies in the south-east of Berlin
        string.CompareOrdinal(times[ETimeType.QiblaTime], times[ETimeType.FajrEnd]).Should().BePositive();
        string.CompareOrdinal(times[ETimeType.QiblaTime], times[ETimeType.DhuhrStart]).Should().BeNegative();
    }

    [Fact]
    public async Task GetPrayerTimesAsync_GenericConfiguration_UsesShafiiAndCorrectedVersion()
    {
        // ARRANGE
        // a time that was switched to this provider without its own settings
        List<GenericSettingConfiguration> configurations =
        [
            new GenericSettingConfiguration { TimeType = ETimeType.AsrStart, Source = EDynamicPrayerTimeProviderType.Acaroglu },
        ];

        // ACT
        Dictionary<ETimeType, string> times = await GetTimes(configurations);

        // ASSERT
        times.Should().BeEquivalentTo(new Dictionary<ETimeType, string> { [ETimeType.AsrStart] = "16 16:30" });
    }

    [Fact]
    public async Task GetPrayerTimesAsync_WrongLocationData_Throws()
    {
        // ARRANGE
        BaseLocationData locationData = Substitute.For<BaseLocationData>();

        // ACT
        Func<Task> act = () => _provider.GetPrayerTimesAsync(s_date, locationData, [], default);

        // ASSERT
        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task GetPrayerTimesAsync_ExtremeTimeOfConfiguration_DecidesBetweenEarliestAndLatestTime()
    {
        // ARRANGE
        // al-ʿaṣr is a latest time in the dissertation (16:30 in its Table 6.2), al-iṣfirār an
        // earliest one (18:41). The other extremes are calculated by this app.
        static AcarogluCalculationConfiguration Create(ETimeType timeType, EAcarogluExtremeTime extremeTime)
        {
            return new AcarogluCalculationConfiguration
            {
                TimeType = timeType,
                Version = EAcarogluAlgorithmVersion.Dissertation,
                HighLatitudeMethod = EAcarogluHighLatitudeMethod.InikasAlFusul,
                ExtremeTime = extremeTime,
            };
        }

        // ACT
        // the end of the midday prayer and the beginning of the afternoon prayer are the same
        // phenomenon, so one profile can hold both of its extremes
        Dictionary<ETimeType, string> times = await GetTimes(
        [
            Create(ETimeType.DhuhrEnd, EAcarogluExtremeTime.Earliest),
            Create(ETimeType.AsrStart, EAcarogluExtremeTime.AsInDissertation),
            Create(ETimeType.AsrMithlayn, EAcarogluExtremeTime.Latest),
            Create(ETimeType.AsrKaraha, EAcarogluExtremeTime.Latest),
            Create(ETimeType.MaghribIshtibak, EAcarogluExtremeTime.Earliest),
            Create(ETimeType.IshaEnd, EAcarogluExtremeTime.Latest),
        ]);

        // ASSERT
        times.Should().BeEquivalentTo(new Dictionary<ETimeType, string>
        {
            [ETimeType.DhuhrEnd] = "16 16:24",
            [ETimeType.AsrStart] = "16 16:30",
            [ETimeType.AsrMithlayn] = "16 17:21",
            [ETimeType.AsrKaraha] = "16 18:45",
            [ETimeType.MaghribIshtibak] = "16 20:19",
            [ETimeType.IshaEnd] = "17 04:48",
        });
    }

    #endregion GetPrayerTimesAsync

    #region GetLocationInfo

    [Fact]
    public async Task GetLocationInfo_OutlineFound_ReturnsItWithTheTimezoneOfThePlace()
    {
        // ARRANGE
        ProfilePlaceInfo place = CreatePlace();
        _geometryServiceMock
            .GetCityOutlineAsync(place, Arg.Any<CancellationToken>())
            .Returns(new AcarogluCityOutline(new AcarogluCityGeometry(47.2, 47.3, 11.3, 11.5, 2300, 570), HasOutline: true, HasElevations: true));

        // ACT
        BaseLocationData locationData = await _provider.GetLocationInfo(place, default);

        // ASSERT
        locationData.Should().BeEquivalentTo(new AcarogluLocationData
        {
            SouthernmostLatitude = 47.2,
            NorthernmostLatitude = 47.3,
            WesternmostLongitude = 11.3,
            EasternmostLongitude = 11.5,
            HighestElevation = 2300,
            HorizonElevation = 570,
            TimezoneName = "Europe/Vienna",
            HasOutline = true,
            HasElevations = true,
        });
    }

    [Fact]
    public async Task GetLocationInfo_CityWithListedHeights_UsesThemInsteadOfTheOnesOfTheElevationService()
    {
        // ARRANGE
        // Berlin as the outline and elevation services return it on 2026-12-01
        ProfilePlaceInfo place = CreatePlace();
        _geometryServiceMock
            .GetCityOutlineAsync(place, Arg.Any<CancellationToken>())
            .Returns(new AcarogluCityOutline(new AcarogluCityGeometry(52.33824, 52.67551, 13.08835, 13.76116, 115, 27), HasOutline: true, HasElevations: true));

        // ACT
        var locationData = (AcarogluLocationData)await _provider.GetLocationInfo(place, default);

        // ASSERT
        // the heights the dissertation calculates with (AcarogluHeightCorrections)
        locationData.HighestElevation.Should().Be(117.6);
        locationData.HorizonElevation.Should().Be(0.0);
        locationData.HasListedElevations.Should().BeTrue();
        locationData.SouthernmostLatitude.Should().Be(52.33824);
    }

    [Fact]
    public async Task GetLocationInfo_CityWithoutListedHeights_KeepsTheOnesOfTheElevationService()
    {
        // ARRANGE
        ProfilePlaceInfo place = CreatePlace();
        _geometryServiceMock
            .GetCityOutlineAsync(place, Arg.Any<CancellationToken>())
            .Returns(new AcarogluCityOutline(new AcarogluCityGeometry(47.2, 47.3, 11.3, 11.5, 2300, 570), HasOutline: true, HasElevations: true));

        // ACT
        var locationData = (AcarogluLocationData)await _provider.GetLocationInfo(place, default);

        // ASSERT
        locationData.HighestElevation.Should().Be(2300);
        locationData.HorizonElevation.Should().Be(570);
        locationData.HasListedElevations.Should().BeFalse();
    }

    #endregion GetLocationInfo

    private async Task<Dictionary<ETimeType, string>> GetTimes(List<GenericSettingConfiguration> configurations)
    {
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times =
            await _provider.GetPrayerTimesAsync(s_date, s_berlin, configurations, default);

        return times.ToDictionary(
            x => x.TimeType,
            x => x.ZonedDateTime.ToString("dd HH:mm", System.Globalization.CultureInfo.InvariantCulture));
    }

    // Table 6.2 and Table B.1 belong to the dissertation as submitted
    private static AcarogluCalculationConfiguration CreateConfiguration(
        ETimeType timeType,
        EAcarogluTwilight twilight = EAcarogluTwilight.Ahmar)
    {
        return new AcarogluCalculationConfiguration
        {
            TimeType = timeType,
            Twilight = twilight,
            Version = EAcarogluAlgorithmVersion.Dissertation,
            HighLatitudeMethod = EAcarogluHighLatitudeMethod.InikasAlFusul,
        };
    }

    private static ProfilePlaceInfo CreatePlace()
    {
        return new ProfilePlaceInfo
        {
            Latitude = 47.2692124M,
            Longitude = 11.4041024M,
            InfoLanguageCode = "de",
            Country = "Österreich",
            City = "Innsbruck",
            CityDistrict = "",
            PostCode = "6020",
            Street = "",
            TimezoneInfo = new TimezoneInfo { Name = "Europe/Vienna" },
        };
    }
}
