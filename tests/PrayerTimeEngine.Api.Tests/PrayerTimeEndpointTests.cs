using System.Net;
using System.Text;
using System.Text.Json;
using NodaTime;
using NSubstitute;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Muwaqqit.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;

namespace PrayerTimeEngine.Api.Tests;

public sealed class PrayerTimeEndpointTests : IDisposable
{
    private readonly IDynamicPrayerTimeProvider _provider = Substitute.For<IDynamicPrayerTimeProvider>();
    private readonly ApiFactory _factory = new();
    private readonly HttpClient _client;

    public PrayerTimeEndpointTests()
    {
        IDynamicPrayerTimeProviderFactory providers = Substitute.For<IDynamicPrayerTimeProviderFactory>();
        providers.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(Arg.Any<EDynamicPrayerTimeProviderType>()).Returns(_provider);
        _provider.GetUnsupportedTimeTypes().Returns([ETimeType.FajrGhalas]);
        _factory.DynamicProviders = providers;
        _client = _factory.CreateAppClient();
    }

    public void Dispose() => _factory.Dispose();

    private const string Place = """
        "place": { "externalId": "8182617", "latitude": 47.2695153, "longitude": 11.3971372, "languageCode": "de",
                   "country": "Österreich", "state": "Tirol", "city": "Innsbruck", "timezone": "Europe/Vienna" }
        """;

    private static StringContent Json(string json) => new(json, Encoding.UTF8, "application/json");

    private Task<HttpResponseMessage> PostAsync(string provider, string date, string configurations, string place = Place) =>
        _client.PostAsync("/v1/prayer-times/dynamic", Json($$"""
            { "provider": "{{provider}}", "date": "{{date}}", {{place}}, "configurations": [ {{configurations}} ] }
            """));

    [Fact]
    public async Task Dynamic_ValidRequest_AnswersTimesWithOffsetAndMinuteAdjustment()
    {
        // ARRANGE
        DateTimeZone vienna = DateTimeZoneProviders.Tzdb["Europe/Vienna"];
        BaseLocationData location = Substitute.For<BaseLocationData>();
        ProfilePlaceInfo? askedPlace = null;
        ZonedDateTime? askedDate = null;
        _provider.GetLocationInfo(Arg.Do<ProfilePlaceInfo>(x => askedPlace = x), Arg.Any<CancellationToken>()).Returns(location);
        _provider.GetPrayerTimesAsync(Arg.Do<ZonedDateTime>(x => askedDate = x), location, Arg.Any<List<GenericSettingConfiguration>>(), Arg.Any<CancellationToken>())
            .Returns(
            [
                (ETimeType.DhuhrStart, new LocalDateTime(2026, 12, 20, 12, 1).InZoneStrictly(vienna)),
                (ETimeType.FajrEnd, new LocalDateTime(2026, 12, 20, 7, 52).InZoneStrictly(vienna)),
            ]);

        // ACT
        HttpResponseMessage response = await PostAsync("Fazilet", "2026-12-20", """
            { "$type": "GenericConfig", "timeType": "FajrEnd", "source": "Fazilet" },
            { "$type": "GenericConfig", "timeType": "DhuhrStart", "source": "Fazilet", "minuteAdjustment": 2 }
            """);

        // ASSERT
        string body = await response.Content.ReadAsStringAsync();
        response.StatusCode.Should().Be(HttpStatusCode.OK, body);
        JsonElement result = JsonDocument.Parse(body).RootElement;
        result.GetProperty("provider").GetString().Should().Be("Fazilet");
        result.GetProperty("timezone").GetString().Should().Be("Europe/Vienna");
        result.GetProperty("times").EnumerateArray()
            .Select(x => (x.GetProperty("timeType").GetString(), x.GetProperty("time").GetString()))
            .Should().Equal(("FajrEnd", "2026-12-20T07:52:00+01:00"), ("DhuhrStart", "2026-12-20T12:03:00+01:00"));

        askedDate.Should().Be(new LocalDate(2026, 12, 20).AtStartOfDayInZone(vienna));
        askedPlace!.Country.Should().Be("Österreich");
        askedPlace.TimezoneInfo.Name.Should().Be("Europe/Vienna");
        askedPlace.TimezoneInfo.UtcOffsetSeconds.Should().Be(3600);
    }

    [Theory]
    [InlineData("Fazilet", "20.12.2026", "Europe/Vienna", "\"source\": \"Fazilet\", \"timeType\": \"FajrEnd\"")]
    [InlineData("Fazilet", "2026-12-20", "Mars/Olympus", "\"source\": \"Fazilet\", \"timeType\": \"FajrEnd\"")]
    [InlineData("Fazilet", "2026-12-20", "Europe/Vienna", "\"source\": \"Semerkand\", \"timeType\": \"FajrEnd\"")]
    [InlineData("Fazilet", "2026-12-20", "Europe/Vienna", "\"source\": \"Fazilet\", \"timeType\": \"FajrGhalas\"")]
    [InlineData("None", "2026-12-20", "Europe/Vienna", "\"source\": \"None\", \"timeType\": \"FajrEnd\"")]
    public async Task Dynamic_InvalidRequest_AnswersBadRequest(string provider, string date, string timezone, string configuration)
    {
        // ACT
        HttpResponseMessage response = await PostAsync(provider, date, $$"""{ "$type": "GenericConfig", {{configuration}} }""",
            Place.Replace("Europe/Vienna", timezone, StringComparison.Ordinal));

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        await _provider.DidNotReceiveWithAnyArgs().GetPrayerTimesAsync(default, default!, default!, default);
    }

    [Fact]
    public async Task Dynamic_ProviderKnowsNoLocation_AnswersNotFound()
    {
        // ARRANGE
        _provider.GetLocationInfo(default!, default).ReturnsForAnyArgs((BaseLocationData)null!);

        // ACT
        HttpResponseMessage response = await PostAsync("Semerkand", "2026-12-20", """{ "$type": "GenericConfig", "timeType": "FajrEnd", "source": "Semerkand" }""");

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Dynamic_AcarogluWhileSwitchedOff_AnswersForbidden()
    {
        // ACT
        HttpResponseMessage response = await PostAsync("Acaroglu", "2026-12-20", """{ "$type": "GenericConfig", "timeType": "DhuhrStart", "source": "Acaroglu" }""");

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Dynamic_DerivedConfiguration_IsReadWithItsOwnFields()
    {
        // ARRANGE
        List<GenericSettingConfiguration>? askedConfigurations = null;
        BaseLocationData location = Substitute.For<BaseLocationData>();
        _provider.GetLocationInfo(default!, default).ReturnsForAnyArgs(location);
        _provider.GetPrayerTimesAsync(default, default!, Arg.Do<List<GenericSettingConfiguration>>(x => askedConfigurations = x), default)
            .ReturnsForAnyArgs([]);

        // ACT
        HttpResponseMessage response = await PostAsync("Muwaqqit", "2026-12-20",
            """{ "$type": "MuwaqqitDegreeConfig", "timeType": "FajrStart", "source": "Muwaqqit", "degree": -18.5 }""");

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        askedConfigurations.Should().ContainSingle()
            .Which.Should().BeOfType<MuwaqqitDegreeCalculationConfiguration>()
            .Which.Degree.Should().Be(-18.5);
    }

    [Fact]
    public async Task Mosque_InvalidDate_AnswersBadRequest()
    {
        // ACT
        HttpResponseMessage response = await _client.GetAsync("/v1/prayer-times/mosque/MyMosq/1234?date=gestern");

        // ASSERT
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("error").GetString().Should().Contain("yyyy-MM-dd");
    }
}
