using System.Net;
using System.Text.Json;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.LocationIQ.DTOs;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.Api.Tests;

/// <summary>
/// The place routes must answer exactly like the Cloudflare Worker (Server/Api/test/index.test.ts uses
/// the same LocationIQ answers), so the app can switch between both by the base address.
/// </summary>
public sealed class PlaceEndpointTests : IDisposable
{
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public PlaceEndpointTests()
    {
        _client = _factory.CreateAppClient();
    }

    public void Dispose() => _factory.Dispose();

    private static T ReadTestData<T>(string fileName) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(TestDataHelper.LOCATIONIQ_TEST_DATA_FILE_PATH, fileName)))!;

    private async Task<JsonElement> GetJsonAsync(string path, HttpStatusCode expectedStatus = HttpStatusCode.OK)
    {
        HttpResponseMessage response = await _client.GetAsync(path);
        response.StatusCode.Should().Be(expectedStatus, await response.Content.ReadAsStringAsync());
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
    }

    [Fact]
    public async Task Search_LocationIQPlaces_AnswersTheWorkersShape()
    {
        // ARRANGE
        _factory.LocationIQ.GetPlacesAsync("en", "venloer str. 160, köln", "test-locationiq-key", Arg.Any<CancellationToken>())
            .Returns(ReadTestData<List<LocationIQPlace>>("SearchedPlacesInfoCologneGrandMosqueAddress.txt"));

        // ACT
        JsonElement places = await GetJsonAsync("/v1/places/search?q=Venloer%20Str.%20160,%20K%C3%B6ln&lang=en");

        // ASSERT
        places.GetArrayLength().Should().Be(2);
        JsonElement first = places[0];
        first.GetProperty("externalId").GetString().Should().Be("151467218");
        first.GetProperty("latitude").GetString().Should().Be("50.9457534");
        first.GetProperty("longitude").GetString().Should().Be("6.92839361");
        first.GetProperty("languageCode").GetString().Should().Be("en");
        first.GetProperty("country").GetString().Should().Be("Germany");
        first.GetProperty("state").GetString().Should().Be("North Rhine-Westphalia");
        first.GetProperty("city").GetString().Should().Be("Cologne");
        first.GetProperty("cityDistrict").GetString().Should().Be("Ehrenfeld");
        first.GetProperty("postCode").GetString().Should().Be("50823");
        first.GetProperty("street").GetString().Should().Be("Venloer Straße 160");
    }

    [Fact]
    public async Task Search_PlacesWithoutCityOrCountry_AreLeftOut()
    {
        // ARRANGE
        _factory.LocationIQ.GetPlacesAsync(default!, default!, default!, default).ReturnsForAnyArgs(
        [
            new LocationIQPlace { OsmID = "1", Latitude = "1", Longitude = "1", Address = new LocationIQAddress { State = "Tirol", Country = "Österreich" } },
            new LocationIQPlace { OsmID = "2", Latitude = "1", Longitude = "1", Address = new LocationIQAddress { City = "Nowhere" } },
            new LocationIQPlace { OsmID = "3", Latitude = "1", Longitude = "1", Address = new LocationIQAddress { City = "Innsbruck", Country = "Österreich" } },
        ]);

        // ACT
        JsonElement places = await GetJsonAsync("/v1/places/search?q=Innsbruck&lang=de");

        // ASSERT
        places.EnumerateArray().Select(x => x.GetProperty("externalId").GetString()).Should().Equal("3");
    }

    [Fact]
    public async Task Search_WholeCity_MissingPartsAreEmptyTexts()
    {
        // ARRANGE
        _factory.LocationIQ.GetPlacesAsync(default!, default!, default!, default).ReturnsForAnyArgs(
        [
            new LocationIQPlace { OsmID = "62496", Latitude = "50.0820384", Longitude = "8.2416556", Address = new LocationIQAddress { City = "Wiesbaden", State = "Hessen", Country = "Deutschland" } },
        ]);

        // ACT
        JsonElement wiesbaden = (await GetJsonAsync("/v1/places/search?q=Wiesbaden&lang=de"))[0];

        // ASSERT
        wiesbaden.GetProperty("cityDistrict").GetString().Should().BeEmpty();
        wiesbaden.GetProperty("postCode").GetString().Should().BeEmpty();
        wiesbaden.GetProperty("street").GetString().Should().BeEmpty();
    }

    [Fact]
    public async Task Search_LocationIQFindsNothing_AnswersEmptyList()
    {
        // ARRANGE
        _factory.LocationIQ.GetPlacesAsync(default!, default!, default!, default)
            .ThrowsAsyncForAnyArgs(new ExternalServiceException("LocationIQ", EExternalServiceFailure.NotFound, httpStatusCode: 404));

        // ACT
        JsonElement places = await GetJsonAsync("/v1/places/search?q=xyz&lang=de");

        // ASSERT
        places.GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Search_SameSearchTwice_AsksLocationIQOnlyOnce()
    {
        // ARRANGE
        _factory.LocationIQ.GetPlacesAsync(default!, default!, default!, default).ReturnsForAnyArgs([]);

        // ACT
        await GetJsonAsync("/v1/places/search?q=Wien&lang=de");
        await GetJsonAsync("/v1/places/search?q=Wien&lang=de");

        // ASSERT
        await _factory.LocationIQ.ReceivedWithAnyArgs(1).GetPlacesAsync(default!, default!, default!, default);
    }

    [Fact]
    public async Task Reverse_PlaceWithoutCity_KeepsCityNull()
    {
        // ARRANGE
        _factory.LocationIQ.GetSpecificPlaceAsync("tr", 47.1M, 11.2M, "5", "test-locationiq-key", Arg.Any<CancellationToken>())
            .Returns(new LocationIQPlace { OsmID = "5", Latitude = "47.1", Longitude = "11.2", Address = new LocationIQAddress { State = "Tirol", Country = "Avusturya" } });

        // ACT
        JsonElement place = await GetJsonAsync("/v1/places/reverse?lat=47.1&lon=11.2&osmId=5&lang=tr");

        // ASSERT
        place.GetProperty("city").ValueKind.Should().Be(JsonValueKind.Null);
        place.GetProperty("state").GetString().Should().Be("Tirol");
    }

    [Fact]
    public async Task Timezone_LocationIQTimezone_AnswersNameShortNameAndOffset()
    {
        // ARRANGE
        _factory.LocationIQ.GetTimezoneAsync(default, default, default!, default)
            .ReturnsForAnyArgs(ReadTestData<LocationIQTimezoneResponseDTO>("TimezoneInfoCET.txt"));

        // ACT
        JsonElement timezone = await GetJsonAsync("/v1/timezone?lat=1&lon=1");

        // ASSERT
        timezone.GetProperty("name").GetString().Should().Be("Central European Time");
        timezone.GetProperty("shortName").GetString().Should().Be("CET");
        timezone.GetProperty("utcOffsetSeconds").GetInt32().Should().Be(3600);
    }

    [Fact]
    public async Task CityOutline_GeoJson_IsPassedOn()
    {
        // ARRANGE
        const string GeoJson = """{"type":"Polygon","coordinates":[[[13.1,52.3],[13.7,52.3],[13.7,52.7],[13.1,52.3]]]}""";
        _factory.LocationIQ.GetCityOutlineAsync(default, default, default!, default).ReturnsForAnyArgs(
            new LocationIQOutlineResponseDTO { DisplayName = "Berlin, Deutschland", GeoJson = JsonDocument.Parse(GeoJson).RootElement });

        // ACT
        JsonElement outline = await GetJsonAsync("/v1/city-outline?lat=52.51861&lon=13.40833");

        // ASSERT
        outline.GetProperty("displayName").GetString().Should().Be("Berlin, Deutschland");
        outline.GetProperty("geoJson").GetProperty("type").GetString().Should().Be("Polygon");
    }

    [Theory]
    [InlineData(EExternalServiceFailure.RateLimited, HttpStatusCode.TooManyRequests)]
    [InlineData(EExternalServiceFailure.NotFound, HttpStatusCode.NotFound)]
    [InlineData(EExternalServiceFailure.RequestRejected, HttpStatusCode.BadGateway)]
    [InlineData(EExternalServiceFailure.ServerError, HttpStatusCode.BadGateway)]
    public async Task Timezone_LocationIQFails_KeepsTheMeaningForTheApp(EExternalServiceFailure failure, HttpStatusCode expectedStatus)
    {
        // ARRANGE
        _factory.LocationIQ.GetTimezoneAsync(default, default, default!, default)
            .ThrowsAsyncForAnyArgs(new ExternalServiceException("LocationIQ", failure));

        // ACT
        JsonElement error = await GetJsonAsync("/v1/timezone?lat=1&lon=1", expectedStatus);

        // ASSERT
        error.GetProperty("error").GetString().Should().StartWith("LocationIQ");
    }

    [Theory]
    [InlineData("/v1/places/search?lang=de")]
    [InlineData("/v1/places/search?q=K%C3%B6ln&lang=deutsch")]
    [InlineData("/v1/timezone?lat=abc&lon=1")]
    [InlineData("/v1/places/reverse?lat=1&lon=1&osmId=x1&lang=de")]
    public async Task InvalidParameters_AnswerBadRequest(string path)
    {
        // ACT
        JsonElement error = await GetJsonAsync(path, HttpStatusCode.BadRequest);

        // ASSERT
        error.GetProperty("error").GetString().Should().StartWith("Parameter");
        _factory.LocationIQ.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Requests_WithoutAppKeyOrAppUserAgent_AreRejected()
    {
        // ARRANGE
        HttpClient anonymous = _factory.CreateClient();
        HttpClient wrongAgent = _factory.CreateClient();
        wrongAgent.DefaultRequestHeaders.Add("X-App-Key", ApiFactory.AppKey);
        wrongAgent.DefaultRequestHeaders.UserAgent.ParseAdd("curl/8.5.0");

        // ACT
        HttpResponseMessage withoutKey = await anonymous.GetAsync("/v1/timezone?lat=1&lon=1");
        HttpResponseMessage withWrongAgent = await wrongAgent.GetAsync("/v1/timezone?lat=1&lon=1");
        HttpResponseMessage health = await anonymous.GetAsync("/health");

        // ASSERT
        withoutKey.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        withWrongAgent.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        health.StatusCode.Should().Be(HttpStatusCode.OK);
        _factory.LocationIQ.ReceivedCalls().Should().BeEmpty();
    }

    [Fact]
    public async Task Requests_AboveTheRateLimit_AreRejectedWith429()
    {
        // ARRANGE
        using var factory = new ApiFactory { RequestsPerMinute = 2 };
        HttpClient client = factory.CreateAppClient();
        factory.LocationIQ.GetPlacesAsync(default!, default!, default!, default).ReturnsForAnyArgs([]);

        // ACT
        HttpStatusCode[] statuses =
        [
            (await client.GetAsync("/v1/places/search?q=a&lang=de")).StatusCode,
            (await client.GetAsync("/v1/places/search?q=b&lang=de")).StatusCode,
            (await client.GetAsync("/v1/places/search?q=c&lang=de")).StatusCode,
        ];

        // ASSERT
        statuses.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.TooManyRequests);
    }
}
