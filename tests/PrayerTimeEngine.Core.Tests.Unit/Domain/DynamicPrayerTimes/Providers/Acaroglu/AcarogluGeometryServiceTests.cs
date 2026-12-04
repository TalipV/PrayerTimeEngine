using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models.DTOs;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ.DTOs;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.DynamicPrayerTimes.Providers.Acaroglu;

public class AcarogluGeometryServiceTests
{
    private readonly ILocationIQApiService _locationIQApiServiceMock = Substitute.For<ILocationIQApiService>();
    private readonly IOpenMeteoApiClient _openMeteoApiClientMock = Substitute.For<IOpenMeteoApiClient>();
    private readonly AcarogluGeometryService _service;

    // a city of 0.2° x 0.4° around the place, and far away a second area that belongs to it
    private const string CityGeoJson =
        """
        {
          "type": "MultiPolygon",
          "coordinates": [
            [[[20.0, 60.0], [20.1, 60.0], [20.1, 60.1], [20.0, 60.1], [20.0, 60.0]]],
            [[[11.2, 47.2], [11.6, 47.2], [11.6, 47.4], [11.2, 47.4], [11.2, 47.2]]]
          ]
        }
        """;

    private static readonly BasicPlaceInfo s_place = new()
    {
        Latitude = 47.3M,
        Longitude = 11.4M,
        InfoLanguageCode = "de",
        Country = "Österreich",
        City = "Innsbruck",
        CityDistrict = "",
        PostCode = "6020",
        Street = "",
    };

    public AcarogluGeometryServiceTests()
    {
        _service = new AcarogluGeometryService(
            _locationIQApiServiceMock,
            _openMeteoApiClientMock,
            "key",
            NullLogger<AcarogluGeometryService>.Instance);
    }

    [Fact]
    public async Task GetCityOutlineAsync_OutlineAndElevationsFound_ReturnsExtremesOfTheAreaThePlaceLiesIn()
    {
        // ARRANGE
        SetUpOutline(CityGeoJson);

        // a plain at 500 m with a summit of 900 m in the north-east of the city and a valley of
        // 300 m to the west of it, outside the city but within sight of the summit
        SetUpElevations((latitude, longitude) =>
            latitude > 47.35 && longitude > 11.55 ? 900.0
            : longitude < 11.1 ? 300.0
            : 500.0);

        // ACT
        AcarogluCityOutline outline = await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        outline.HasOutline.Should().BeTrue();
        outline.HasElevations.Should().BeTrue();
        outline.Geometry.Should().Be(new AcarogluCityGeometry(47.2, 47.4, 11.2, 11.6, HighestElevation: 900.0, HorizonElevation: 300.0));
    }

    [Fact]
    public async Task GetCityOutlineAsync_LowlandBeyondTheVisibleHorizon_IsIgnored()
    {
        // ARRANGE
        SetUpOutline(CityGeoJson);

        // From the summit of 600 m the horizon is at most 94 km away (Eq. 4.77). The lowland of
        // 100 m begins 115 km to the south, so the plateau of 500 m is the lowest land in sight.
        SetUpElevations((latitude, longitude) =>
            latitude < 46.3 ? 100.0
            : latitude > 47.35 && longitude > 11.55 ? 600.0
            : 500.0);

        // ACT
        AcarogluCityOutline outline = await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        outline.Geometry.HighestElevation.Should().Be(600.0);
        outline.Geometry.HorizonElevation.Should().Be(500.0);
    }

    [Fact]
    public async Task GetCityOutlineAsync_SummitNarrowerThanTheGrid_IsFoundByTheFinerSearch()
    {
        // ARRANGE
        SetUpOutline(CityGeoJson);

        // The first grid has a sample every 0.012° of latitude and 0.024° of longitude. A hill that
        // rises linearly within 0.02° around a point between the samples is 60 m higher than the
        // plain at its top.
        const double SummitLatitude = 47.3065;
        const double SummitLongitude = 11.4130;
        SetUpElevations((latitude, longitude) =>
        {
            double distance = Math.Sqrt(Math.Pow(latitude - SummitLatitude, 2) + Math.Pow(longitude - SummitLongitude, 2));
            return 500.0 + Math.Max(0.0, 60.0 * (1.0 - (distance / 0.02)));
        });

        // ACT
        AcarogluCityOutline outline = await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        // within 2 m of the top; the first grid alone finds at most 536 m
        outline.Geometry.HighestElevation.Should().BeInRange(558.0, 560.0);
    }

    [Fact]
    public async Task GetCityOutlineAsync_PlaceKnownAsPointOnly_TreatsItAsSinglePoint()
    {
        // ARRANGE
        SetUpOutline("""{ "type": "Point", "coordinates": [11.4, 47.3] }""");
        SetUpElevations((_, _) => 574.0);

        // ACT
        AcarogluCityOutline outline = await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        outline.HasOutline.Should().BeFalse();
        outline.HasElevations.Should().BeTrue();
        outline.Geometry.Should().Be(new AcarogluCityGeometry(47.3, 47.3, 11.4, 11.4, HighestElevation: 574.0, HorizonElevation: 574.0));
        outline.Geometry.LocalHeight.Should().Be(0.0);
    }

    [Fact]
    public async Task GetCityOutlineAsync_OutlineServiceFails_FallsBackToSinglePoint()
    {
        // ARRANGE
        _locationIQApiServiceMock
            .GetCityOutlineAsync(default, default, default!, default)
            .ThrowsAsyncForAnyArgs(new HttpRequestException("no connection"));
        SetUpElevations((_, _) => 574.0);

        // ACT
        AcarogluCityOutline outline = await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        outline.HasOutline.Should().BeFalse();
        outline.Geometry.SouthernmostLatitude.Should().Be(47.3);
        outline.Geometry.EasternmostLongitude.Should().Be(11.4);
    }

    [Fact]
    public async Task GetCityOutlineAsync_ElevationServiceFails_ReturnsOutlineWithoutHeights()
    {
        // ARRANGE
        SetUpOutline(CityGeoJson);
        _openMeteoApiClientMock
            .GetElevationsAsync(default!, default!, default)
            .ThrowsAsyncForAnyArgs(new HttpRequestException("no connection"));

        // ACT
        AcarogluCityOutline outline = await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        outline.HasOutline.Should().BeTrue();
        outline.HasElevations.Should().BeFalse();
        outline.Geometry.Should().Be(new AcarogluCityGeometry(47.2, 47.4, 11.2, 11.6, HighestElevation: 0.0, HorizonElevation: 0.0));
    }

    [Fact]
    public async Task GetCityOutlineAsync_Always_AsksForAtMostHundredCoordinatesPerRequest()
    {
        // ARRANGE
        SetUpOutline(CityGeoJson);
        var requestSizes = new List<int>();
        SetUpElevations((_, _) => 500.0, requestSizes);

        // ACT
        await _service.GetCityOutlineAsync(s_place, default);

        // ASSERT
        requestSizes.Should().NotBeEmpty().And.OnlyContain(x => x <= 100);
        requestSizes.Count.Should().BeLessThanOrEqualTo(11);
    }

    private void SetUpOutline(string geoJson)
    {
        _locationIQApiServiceMock
            .GetCityOutlineAsync(s_place.Latitude, s_place.Longitude, "key", Arg.Any<CancellationToken>())
            .Returns(new LocationIQOutlineResponseDTO { GeoJson = JsonDocument.Parse(geoJson).RootElement });
    }

    private void SetUpElevations(Func<double, double, double> getElevation, List<int>? requestSizes = null)
    {
        _openMeteoApiClientMock
            .GetElevationsAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                double[] latitudes = Parse(callInfo.ArgAt<string>(0));
                double[] longitudes = Parse(callInfo.ArgAt<string>(1));
                requestSizes?.Add(latitudes.Length);

                return new OpenMeteoElevationResponseDTO
                {
                    Elevation = [.. latitudes.Zip(longitudes, getElevation)],
                };
            });
    }

    private static double[] Parse(string values)
    {
        return [.. values.Split(',').Select(x => double.Parse(x, CultureInfo.InvariantCulture))];
    }
}
