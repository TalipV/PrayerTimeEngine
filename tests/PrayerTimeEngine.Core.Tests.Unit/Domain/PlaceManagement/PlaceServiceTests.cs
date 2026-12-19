using System.Net;
using PrayerTimeEngine.Core.Common.Http;
using PrayerTimeEngine.Core.Data.JsonSerialization;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Services.PlaceApi;
using PrayerTimeEngine.Core.Infrastructure;
using PrayerTimeEngine.Core.Tests.Common;
using Refit;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.PlaceManagement;

/// <summary>
/// The place service only copies the answers of the place API (Server/Api) into the app's models.
/// Filtering and converting the LocationIQ answers is tested in Server/Api/test.
/// </summary>
public class PlaceServiceTests : BaseTest
{
    private readonly MockHttpMessageHandler _mockHttpMessageHandler;
    private readonly PlaceService _placeService;
    private readonly List<Uri> _requestedUris = [];

    public PlaceServiceTests()
    {
        _mockHttpMessageHandler = new MockHttpMessageHandler();
        var httpClient = new HttpClient(_mockHttpMessageHandler)
        {
            BaseAddress = new Uri("https://place-api.example/")
        };
        _placeService = new PlaceService(
            RestService.ForGenerated<IPlaceApiService>(
                httpClient,
                ExternalServiceErrors.Configure(
                    RefitSettings.ForJsonContext(RefitJsonContext.Default),
                    InfrastructureServiceCollectionExtensions.PlaceApiName,
                    throttle: null)));
    }

    private void RespondWith(string json)
    {
        _mockHttpMessageHandler.HandleRequestFunc = request =>
        {
            _requestedUris.Add(request.RequestUri!);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json) };
        };
    }

    private static BasicPlaceInfo CreatePlace() => new()
    {
        ExternalID = "151467218",
        City = "Köln",
        Country = "Deutschland",
        InfoLanguageCode = "de",
        CityDistrict = "",
        PostCode = "",
        Street = "",
        Latitude = 50.9457534M,
        Longitude = 6.92839361M
    };

    #region SearchPlacesAsync

    [Fact]
    [Trait("Method", "SearchPlacesAsync")]
    public async Task SearchPlacesAsync_PlacesFound_CopiesEveryPartWithoutLosingDigits()
    {
        // ARRANGE
        RespondWith("""
            [{
                "externalId": "151467218", "latitude": "50.9457534", "longitude": "6.928393614248124", "languageCode": "en",
                "country": "Germany", "state": "North Rhine-Westphalia", "city": "Cologne", "cityDistrict": "Ehrenfeld",
                "postCode": "50823", "street": "Venloer Straße 160"
            }]
            """);

        // ACT
        List<BasicPlaceInfo> result = await _placeService.SearchPlacesAsync("Venloer Str. 160, Köln", "en", default);

        // ASSERT
        BasicPlaceInfo place = result.Should().ContainSingle().Subject;
        place.ExternalID.Should().Be("151467218");
        place.Latitude.Should().Be(50.9457534M);
        place.Longitude.Should().Be(6.928393614248124M);
        place.InfoLanguageCode.Should().Be("en");
        place.Country.Should().Be("Germany");
        place.State.Should().Be("North Rhine-Westphalia");
        place.City.Should().Be("Cologne");
        place.CityDistrict.Should().Be("Ehrenfeld");
        place.PostCode.Should().Be("50823");
        place.Street.Should().Be("Venloer Straße 160");
        place.DisplayText.Should().Be("Germany, Cologne, Ehrenfeld, Venloer Straße 160");

        _requestedUris.Should().ContainSingle()
            .Which.PathAndQuery.Should().Be("/v1/places/search?q=Venloer%20Str.%20160%2C%20K%C3%B6ln&lang=en");
    }

    [Fact]
    [Trait("Method", "SearchPlacesAsync")]
    public async Task SearchPlacesAsync_NothingFound_ReturnsEmptyList()
    {
        // ARRANGE
        RespondWith("[]");

        // ACT
        List<BasicPlaceInfo> result = await _placeService.SearchPlacesAsync("xyz", "de", default);

        // ASSERT
        result.Should().BeEmpty();
    }

    #endregion SearchPlacesAsync

    #region GetPlaceBasedOnPlace

    [Fact]
    [Trait("Method", "GetPlaceBasedOnPlace")]
    public async Task GetPlaceBasedOnPlace_PlaceWithoutCity_KeepsCityNullSoTheProvidersFallBackToTheState()
    {
        // ARRANGE
        RespondWith("""
            {
                "externalId": "151467218", "latitude": "50.9457534", "longitude": "6.92839361", "languageCode": "tr",
                "country": "Almanya", "state": "Kuzey Ren-Vestfalya", "city": null, "cityDistrict": "",
                "postCode": "", "street": ""
            }
            """);

        // ACT
        BasicPlaceInfo result = await _placeService.GetPlaceBasedOnPlace(CreatePlace(), "tr", default);

        // ASSERT
        result.City.Should().BeNull();
        result.State.Should().Be("Kuzey Ren-Vestfalya");
        result.InfoLanguageCode.Should().Be("tr");
        _requestedUris.Should().ContainSingle()
            .Which.PathAndQuery.Should().Be("/v1/places/reverse?lat=50.9457534&lon=6.92839361&osmId=151467218&lang=tr");
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, EExternalServiceFailure.RateLimited)]
    [InlineData(HttpStatusCode.BadGateway, EExternalServiceFailure.ServerError)]
    [InlineData(HttpStatusCode.Unauthorized, EExternalServiceFailure.RequestRejected)]
    [Trait("Method", "GetPlaceBasedOnPlace")]
    public async Task GetPlaceBasedOnPlace_UnsuccessfulResponse_ThrowsExceptionNamingServiceAndFailure(HttpStatusCode statusCode, EExternalServiceFailure expectedFailure)
    {
        // ARRANGE
        _mockHttpMessageHandler.HandleRequestFunc = _ => new HttpResponseMessage(statusCode);

        // ACT
        Func<Task> action = () => _placeService.GetPlaceBasedOnPlace(CreatePlace(), "tr", default);

        // ASSERT
        ExternalServiceException exception = (await action.Should().ThrowAsync<ExternalServiceException>()).Subject.Single();
        exception.ServiceName.Should().Be("Ortssuche");
        exception.Failure.Should().Be(expectedFailure);
        exception.HttpStatusCode.Should().Be((int)statusCode);
        exception.Message.Should().StartWith("Ortssuche: ");
    }

    [Fact]
    [Trait("Method", "GetPlaceBasedOnPlace")]
    public async Task GetPlaceBasedOnPlace_NoConnection_ThrowsUnreachable()
    {
        // ARRANGE
        _mockHttpMessageHandler.HandleRequestFunc = _ => throw new HttpRequestException(HttpRequestError.NameResolutionError, "No such host is known.");

        // ACT
        Func<Task> action = () => _placeService.GetPlaceBasedOnPlace(CreatePlace(), "tr", default);

        // ASSERT
        (await action.Should().ThrowAsync<ExternalServiceException>())
            .Which.Should().BeEquivalentTo(new { ServiceName = "Ortssuche", Failure = EExternalServiceFailure.Unreachable });
    }

    #endregion GetPlaceBasedOnPlace

    #region GetTimezoneInfo

    [Fact]
    [Trait("Method", "GetTimezoneInfo")]
    public async Task GetTimezoneInfo_WithValidPlace_ReturnsCorrectTimezoneInfo()
    {
        // ARRANGE
        RespondWith("""{ "name": "Central European Time", "shortName": "CET", "utcOffsetSeconds": 3600 }""");

        // ACT
        ProfilePlaceInfo result = await _placeService.GetTimezoneInfo(CreatePlace(), default);

        // ASSERT
        result.TimezoneInfo.Should().NotBeNull();
        result.TimezoneInfo.DisplayName.Should().Be("CET");
        result.TimezoneInfo.Name.Should().Be("Central European Time");
        result.TimezoneInfo.UtcOffsetSeconds.Should().Be(3600);
        result.City.Should().Be("Köln");
        _requestedUris.Should().ContainSingle()
            .Which.PathAndQuery.Should().Be("/v1/timezone?lat=50.9457534&lon=6.92839361");
    }

    #endregion GetTimezoneInfo
}
