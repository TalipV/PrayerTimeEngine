using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Options;
using NodaTime;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using PrayerTimeEngine.Api.Hosting;
using PrayerTimeEngine.Core.Application;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Data.EntityFramework;
using PrayerTimeEngine.Core.Domain.ApiAccess;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Fazilet.Models;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.MosquePrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Infrastructure;

namespace PrayerTimeEngine.Api.Tests;

/// <summary>
/// The app's services (composed as in the MAUI project) against the real pipeline of the API: both
/// sides have to agree on routes and JSON, and the app must not know any other server.
/// </summary>
public sealed class AppCompositionTests : IDisposable
{
    private const string BackendUrl = "https://api.example.test/";

    private static readonly DateTimeZone s_vienna = DateTimeZoneProviders.Tzdb["Europe/Vienna"];
    private static readonly ZonedDateTime s_date = new LocalDate(2027, 1, 2).AtStartOfDayInZone(s_vienna);

    private readonly string _databasePath = Path.Combine(Path.GetTempPath(), $"pte-app-tests-{Guid.NewGuid():N}.db");
    private readonly IDynamicPrayerTimeProvider _serverProvider = Substitute.For<IDynamicPrayerTimeProvider>();
    private readonly IMosquePrayerTimeProvider _serverMosqueProvider = Substitute.For<IMosquePrayerTimeProvider>();
    private readonly ApiFactory _server = new() { EnableAcaroglu = true };
    private readonly IServiceCollection _appServices = new ServiceCollection();
    private readonly ServiceProvider _app;
    private string _appVersion = ApiArea.PrayerTimeEngine.MinimumAppVersion!;

    public AppCompositionTests()
    {
        _serverProvider.GetUnsupportedTimeTypes().Returns([]);
        _server.DynamicProviders = Substitute.For<IDynamicPrayerTimeProviderFactory>();
        _server.DynamicProviders.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(default).ReturnsForAnyArgs(_serverProvider);
        _server.MosqueProviders = Substitute.For<IMosquePrayerTimeProviderFactory>();
        _server.MosqueProviders.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(default).ReturnsForAnyArgs(_serverMosqueProvider);

        _appServices.AddLogging();
        _appServices.AddSingleton<ISystemInfoService, ServerSystemInfoService>();
        _appServices.AddSingleton<IPreferenceService, InMemoryPreferenceService>();
        _appServices.AddApplication();
        _appServices.AddInfrastructure(_databasePath, BackendUrl, _appVersion);
        _appServices.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = new AppVersionReplacer(() => _appVersion) { InnerHandler = _server.Server.CreateHandler() }));
        _app = _appServices.BuildServiceProvider();

        using AppDbContext dbContext = _app.GetRequiredService<IDbContextFactory<AppDbContext>>().CreateDbContext();
        dbContext.Database.Migrate();
    }

    public void Dispose()
    {
        _app.Dispose();
        _server.Dispose();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        File.Delete(_databasePath);
    }

    /// <summary>Lets a test act as an older version of the app.</summary>
    private sealed class AppVersionReplacer(Func<string> getAppVersion) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.Headers.Remove(ApiTokenMiddleware.AppVersionHeaderName).Should().BeTrue("the app always sends its version");
            request.Headers.Add(ApiTokenMiddleware.AppVersionHeaderName, getAppVersion());
            return base.SendAsync(request, cancellationToken);
        }
    }

    private IApiAccessService Access => _app.GetRequiredService<IApiAccessService>();

    private IDynamicPrayerTimeProvider GetAppProvider(EDynamicPrayerTimeProviderType type) =>
        _app.GetRequiredService<IDynamicPrayerTimeProviderFactory>().GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(type);

    private async Task EnterValidTokenAsync()
    {
        string token = _server.Tokens.Create(ApiArea.PrayerTimeEngine, "app", validUntil: null);
        (await Access.TryUseTokenAsync(token, default)).Should().BeTrue();
    }

    private static GenericSettingConfiguration FaziletConfiguration(int minuteAdjustment = 0) =>
        new() { TimeType = ETimeType.FajrEnd, Source = EDynamicPrayerTimeProviderType.Fazilet, MinuteAdjustment = minuteAdjustment };

    private static readonly FaziletLocationData s_innsbruck = new() { CountryName = "Avusturya", CityName = "Innsbruck" };

    [Fact]
    public void App_EveryHttpClient_TalksToTheOwnServerOnly()
    {
        // ARRANGE
        string[] clientNames = [.. _appServices
            .Select(x => x.ImplementationInstance)
            .OfType<ConfigureNamedOptions<HttpClientFactoryOptions>>()
            .Select(x => x.Name)
            .Where(x => !string.IsNullOrEmpty(x))
            .Select(x => x!)
            .Distinct()];

        // ACT
        IHttpClientFactory httpClientFactory = _app.GetRequiredService<IHttpClientFactory>();
        Uri?[] addresses = [.. clientNames.Select(x => httpClientFactory.CreateClient(x).BaseAddress)];

        // ASSERT
        clientNames.Should().HaveCount(2, "one client is for the places and one for the times");
        addresses.Should().AllBeEquivalentTo(new Uri(BackendUrl));
    }

    [Fact]
    public async Task Token_WrongThenValidThenSwitchedOff_AccessFollows()
    {
        // no token yet: nothing may be asked
        Func<Task> ask = () => GetAppProvider(EDynamicPrayerTimeProviderType.Fazilet).GetPrayerTimesAsync(s_date, s_innsbruck, [FaziletConfiguration()], default);
        (await ask.Should().ThrowAsync<ExternalServiceException>()).Which.HttpStatusCode.Should().Be(401);
        Access.HasAccess.Should().BeFalse();

        // wrong tokens are not stored
        (await Access.TryUseTokenAsync("api_wrong", default)).Should().BeFalse();
        (await Access.TryUseTokenAsync("kein Tökén\n", default)).Should().BeFalse();
        Access.HasAccess.Should().BeFalse();

        // a valid one is
        await EnterValidTokenAsync();
        Access.HasAccess.Should().BeTrue();
        string token = Access.LastToken;

        // switched off on the server: the app has to ask for a token again, but remembers the old one
        _server.Tokens.SetEnabled(_server.Tokens.GetAll(ApiArea.PrayerTimeEngine).Single().Id, enabled: false);
        (await ask.Should().ThrowAsync<ExternalServiceException>()).Which.HttpStatusCode.Should().Be(401);
        Access.HasAccess.Should().BeFalse();
        Access.LastToken.Should().Be(token);
    }

    [Theory]
    [InlineData(EExternalServiceFailure.InvalidResponse)]
    [InlineData(EExternalServiceFailure.Timeout)]
    [InlineData(EExternalServiceFailure.RateLimited)]
    public async Task ServiceBehindTheServerFails_AppNamesItAndDoesNotRetry(EExternalServiceFailure failure)
    {
        // ARRANGE
        await EnterValidTokenAsync();
        _serverMosqueProvider.GetPrayerTimesAsync(default, default!, default).ThrowsAsyncForAnyArgs(new ExternalServiceException("Mawaqit", failure));
        IMosquePrayerTimeProvider provider = _app.GetRequiredService<IMosquePrayerTimeProviderFactory>()
            .GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(EMosquePrayerTimeProviderType.Mawaqit);

        // ACT
        Func<Task> ask = () => provider.GetPrayerTimesAsync(s_date.Date, "hamza-koln", default);

        // ASSERT
        ExternalServiceException exception = (await ask.Should().ThrowAsync<ExternalServiceException>()).Which;
        exception.ServiceName.Should().Be("Mawaqit");
        exception.Failure.Should().Be(failure);
        _serverMosqueProvider.ReceivedCalls().Should().ContainSingle();
    }

    [Theory]
    [InlineData("0.14.9", true)]
    [InlineData("0.15.0", false)]
    [InlineData("1.0", false)]
    public async Task AppVersion_OlderThanTheServerNeeds_IsToldToUpdate(string appVersion, bool isOutdated)
    {
        await EnterValidTokenAsync();
        _appVersion = appVersion;

        Func<Task> ask = () => Access.HasServerChangedAsync(default);

        if (isOutdated)
        {
            (await ask.Should().ThrowAsync<ExternalServiceException>()).Which.HttpStatusCode.Should().Be(426);
        }
        else
        {
            await ask.Should().NotThrowAsync();
        }

        Access.IsAppOutdated.Should().Be(isOutdated);
        Access.HasAccess.Should().BeTrue("the token itself is fine");
    }

    [Fact]
    public async Task ServerUpdated_StoredTimes_AreAskedForAgain()
    {
        // ARRANGE
        await EnterValidTokenAsync();
        ZonedDateTime wrong = new LocalDateTime(2027, 1, 2, 7, 0).InZoneStrictly(s_vienna);
        ZonedDateTime right = wrong.PlusMinutes(56);
        _serverProvider.GetPrayerTimesAsync(default, default!, default!, default).ReturnsForAnyArgs([(ETimeType.FajrEnd, wrong)], [(ETimeType.FajrEnd, right)]);
        IDynamicPrayerTimeProvider provider = GetAppProvider(EDynamicPrayerTimeProviderType.Fazilet);
        (await Access.HasServerChangedAsync(default)).Should().BeFalse("it is the first contact");
        await provider.GetPrayerTimesAsync(s_date, s_innsbruck, [FaziletConfiguration()], default);

        // ACT: as if the stored times came from an older server
        _app.GetRequiredService<IPreferenceService>().SetValue("API_ANSWERS_VERSION", "older");
        bool hasChanged = await Access.HasServerChangedAsync(default);
        await Access.DeleteStoredTimesAsync(default);
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times = await provider.GetPrayerTimesAsync(s_date, s_innsbruck, [FaziletConfiguration()], default);

        // ASSERT
        hasChanged.Should().BeTrue();
        times.Should().Equal((ETimeType.FajrEnd, right));
        (await Access.HasServerChangedAsync(default)).Should().BeFalse();
    }

    [Fact]
    public async Task DerivedTimes_OfANight_ComeFromTheServer()
    {
        // ARRANGE
        await EnterValidTokenAsync();
        ZonedDateTime maghrib = new LocalDateTime(2027, 1, 2, 16, 30).InZoneStrictly(s_vienna);
        ZonedDateTime dhuhr = new LocalDateTime(2027, 1, 2, 12, 20).InZoneStrictly(s_vienna);

        // ACT
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> times = await _app.GetRequiredService<IDerivedTimeService>().GetDerivedTimesAsync(
            [(ETimeType.DhuhrStart, dhuhr), (ETimeType.MaghribStart, maghrib), (ETimeType.IshaEnd, maghrib.PlusHours(12))],
            [new GenericSettingConfiguration { TimeType = ETimeType.DuhaEnd, MinuteAdjustment = -20 }],
            default);

        // ASSERT
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> expected =
        [
            (ETimeType.DuhaEnd, dhuhr.PlusMinutes(-20)),
            (ETimeType.IshaFirstThird, maghrib.PlusHours(4)),
            (ETimeType.IshaMidnight, maghrib.PlusHours(6)),
            (ETimeType.IshaSecondThird, maghrib.PlusHours(8)),
        ];
        times.Should().BeEquivalentTo(expected);
    }

    [Fact]
    public async Task Times_AskedTwice_ComeFromTheServerOnceAndWithoutTheUsersMinutes()
    {
        // ARRANGE
        await EnterValidTokenAsync();
        ZonedDateTime fajrEnd = new LocalDateTime(2027, 1, 2, 7, 56, 30).InZoneStrictly(s_vienna);
        _serverProvider.GetPrayerTimesAsync(default, default!, default!, default).ReturnsForAnyArgs([(ETimeType.FajrEnd, fajrEnd)]);
        IDynamicPrayerTimeProvider provider = GetAppProvider(EDynamicPrayerTimeProviderType.Fazilet);

        // ACT
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> first = await provider.GetPrayerTimesAsync(s_date, s_innsbruck, [FaziletConfiguration()], default);
        List<(ETimeType TimeType, ZonedDateTime ZonedDateTime)> second = await provider.GetPrayerTimesAsync(s_date, s_innsbruck, [FaziletConfiguration(minuteAdjustment: 5)], default);

        // ASSERT
        first.Should().Equal((ETimeType.FajrEnd, fajrEnd));
        second.Should().Equal(first, "the manager adds the minutes, not the provider");
        await _serverProvider.Received(1).GetPrayerTimesAsync(s_date, s_innsbruck, Arg.Any<List<GenericSettingConfiguration>>(), Arg.Any<CancellationToken>());
        await _serverProvider.DidNotReceiveWithAnyArgs().GetLocationInfo(default!, default);
    }

    [Fact]
    public async Task Times_NoneForThatDay_IsTheHintAndNotAnError()
    {
        // ARRANGE
        await EnterValidTokenAsync();
        _serverProvider.GetPrayerTimesAsync(default, default!, default!, default).ThrowsAsyncForAnyArgs(new PrayerTimesNotAvailableForDateException(s_date.Date, "Fazilet"));

        // ACT
        Func<Task> ask = () => GetAppProvider(EDynamicPrayerTimeProviderType.Fazilet).GetPrayerTimesAsync(s_date, s_innsbruck, [FaziletConfiguration()], default);

        // ASSERT
        (await ask.Should().ThrowAsync<PrayerTimesNotAvailableForDateException>()).Which.Date.Should().Be(s_date.Date);
    }

    [Fact]
    public async Task AcarogluSettingsAndLocation_ArriveUnchangedOnBothSides()
    {
        // ARRANGE
        await EnterValidTokenAsync();
        var location = new AcarogluLocationData
        {
            SouthernmostLatitude = 52.3382448,
            NorthernmostLatitude = 52.6755087,
            WesternmostLongitude = 13.088345,
            EasternmostLongitude = 13.7611609,
            HighestElevation = 115,
            HorizonElevation = 28.5,
            TimezoneName = "Europe/Berlin",
            HasOutline = true,
            HasElevations = true,
        };
        var configuration = new AcarogluCalculationConfiguration
        {
            TimeType = ETimeType.IshaStart,
            Twilight = EAcarogluTwilight.Abyad,
            CustomReferenceLatitude = 45.5,
        };
        var place = new ProfilePlaceInfo
        {
            ExternalID = "1",
            Latitude = 52.5m,
            Longitude = 13.4m,
            InfoLanguageCode = "de",
            Country = "Deutschland",
            State = "Berlin",
            City = "Berlin",
            CityDistrict = "",
            PostCode = "",
            Street = "",
            TimezoneInfo = new TimezoneInfo { Name = "Europe/Berlin", DisplayName = "CET", UtcOffsetSeconds = 3600 },
        };
        List<GenericSettingConfiguration>? received = null;
        _serverProvider.GetLocationInfo(default!, default).ReturnsForAnyArgs(location);
        _serverProvider.GetPrayerTimesAsync(default, default!, Arg.Do<List<GenericSettingConfiguration>>(x => received = x), default).ReturnsForAnyArgs([]);
        IDynamicPrayerTimeProvider provider = GetAppProvider(EDynamicPrayerTimeProviderType.Acaroglu);

        // ACT
        BaseLocationData receivedLocation = await provider.GetLocationInfo(place, default);
        await provider.GetPrayerTimesAsync(s_date, receivedLocation, [configuration], default);

        // ASSERT
        receivedLocation.Should().BeEquivalentTo(location, options => options.PreferringRuntimeMemberTypes());
        received.Should().Equal(configuration);
        await _serverProvider.Received(1).GetLocationInfo(
            Arg.Is<ProfilePlaceInfo>(x => x.City == "Berlin" && x.Latitude == 52.5m && x.TimezoneInfo.Name == "Europe/Berlin"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task LocationData_PlaceUnknownToTheProvider_IsNull()
    {
        await EnterValidTokenAsync();
        _serverProvider.GetLocationInfo(default!, default).ReturnsForAnyArgs((BaseLocationData)null!);

        BaseLocationData location = await GetAppProvider(EDynamicPrayerTimeProviderType.Semerkand).GetLocationInfo(
            new ProfilePlaceInfo
            {
                ExternalID = "1",
                Latitude = 0,
                Longitude = 0,
                InfoLanguageCode = "de",
                Country = "X",
                State = "",
                City = "Y",
                CityDistrict = "",
                PostCode = "",
                Street = "",
                TimezoneInfo = new TimezoneInfo { Name = "Etc/UTC", DisplayName = "UTC", UtcOffsetSeconds = 0 },
            },
            default);

        location.Should().BeNull();
    }

    [Fact]
    public async Task Mosque_IdentityAndTimes_ComeFromTheServer()
    {
        // ARRANGE
        await EnterValidTokenAsync();
        IMosqueDailyPrayerTimes serverTimes = Substitute.For<IMosqueDailyPrayerTimes>();
        serverTimes.ExternalID.Returns("hamza-koln");
        serverTimes.Date.Returns(s_date.Date);
        serverTimes.Fajr.Returns(new LocalTime(6, 31));
        serverTimes.IshaCongregation.Returns(new LocalTime(19, 0));
        _serverMosqueProvider.GetMosqueIdentityAsync("id/11504", Arg.Any<CancellationToken>()).Returns(new MosqueIdentity("hamza-koln", "Hamza Moschee"));
        _serverMosqueProvider.GetPrayerTimesAsync(s_date.Date, "hamza-koln", Arg.Any<CancellationToken>()).Returns(serverTimes);
        IMosquePrayerTimeProvider provider = _app.GetRequiredService<IMosquePrayerTimeProviderFactory>()
            .GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(EMosquePrayerTimeProviderType.Mawaqit);

        // ACT
        MosqueIdentity? identity = await provider.GetMosqueIdentityAsync("id/11504", default);
        MosqueIdentity? unknown = await provider.GetMosqueIdentityAsync("gibt-es-nicht", default);
        IMosqueDailyPrayerTimes times = await provider.GetPrayerTimesAsync(s_date.Date, "hamza-koln", default);

        // ASSERT
        identity.Should().Be(new MosqueIdentity("hamza-koln", "Hamza Moschee"));
        unknown.Should().BeNull();
        times.Date.Should().Be(s_date.Date);
        times.Fajr.Should().Be(new LocalTime(6, 31));
        times.Dhuhr.Should().BeNull();
        times.IshaCongregation.Should().Be(new LocalTime(19, 0));
    }

    [Theory]
    [InlineData("../../admin")]
    [InlineData("a?b=c")]
    [InlineData("a//b")]
    public async Task Mosque_IdentifierThatIsNone_IsNotPassedOn(string externalID)
    {
        await EnterValidTokenAsync();
        IMosquePrayerTimeProvider provider = _app.GetRequiredService<IMosquePrayerTimeProviderFactory>()
            .GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(EMosquePrayerTimeProviderType.Mawaqit);

        Func<Task> ask = () => provider.GetMosqueIdentityAsync(externalID, default);

        (await ask.Should().ThrowAsync<ExternalServiceException>()).Which.HttpStatusCode.Should().Be(400);
        await _serverMosqueProvider.DidNotReceiveWithAnyArgs().GetMosqueIdentityAsync(default!, default);
    }
}
