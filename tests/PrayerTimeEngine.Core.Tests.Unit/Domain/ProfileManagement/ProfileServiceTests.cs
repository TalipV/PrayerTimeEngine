using Microsoft.Extensions.Logging;
using NSubstitute;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Models;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers;
using PrayerTimeEngine.Core.Domain.Models;
using PrayerTimeEngine.Core.Domain.PlaceManagement.Models;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Interfaces;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Models.Entities;
using PrayerTimeEngine.Core.Domain.ProfileManagement.Services;
using PrayerTimeEngine.Core.Tests.Common;
using PrayerTimeEngine.Core.Tests.Common.TestData;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.ProfileManagement;

public class ProfileServiceTests : BaseTest
{
    private readonly IProfileRepository _profileRepositoryMock;
    private readonly IDynamicPrayerTimeProviderFactory _dynamicPrayerTimeProviderFactory;
    private readonly ProfileService _profileService;
    private readonly LocationLookupStatusStore _locationLookupStatusStore = new();
    private readonly IAcarogluAccessService _acarogluAccessService = Substitute.For<IAcarogluAccessService>();

    public ProfileServiceTests()
    {
        // the tests cover every provider, so the one that needs unlocking is unlocked
        _acarogluAccessService.IsUnlocked.Returns(true);

        _profileRepositoryMock = Substitute.For<IProfileRepository>();
        _dynamicPrayerTimeProviderFactory = Substitute.For<IDynamicPrayerTimeProviderFactory>();
        _profileService = new ProfileService(
            _profileRepositoryMock,
            _dynamicPrayerTimeProviderFactory,
            new TimeTypeAttributeService(),
            new ProfileVersionStore(),
            _locationLookupStatusStore,
            Substitute.For<ISystemInfoService>(),
            _acarogluAccessService,
            Substitute.For<ILogger<ProfileService>>());
    }

    public static TheoryData<ETimeType> ConfigurableTimeTypeValues => [.. new TimeTypeAttributeService().ConfigurableTypes];

    public static TheoryData<EDynamicPrayerTimeProviderType> DynamicPrayerTimeProviderValues =>
        [.. Enum.GetValues<EDynamicPrayerTimeProviderType>().Where(x => x != EDynamicPrayerTimeProviderType.None)];

    #region GetProfiles

    [Fact]
    [Trait("Method", "GetProfiles")]
    public async Task GetProfiles_NoProfilesInDb_ReturnDefaultProfile()
    {
        // ARRANGE
        _profileRepositoryMock.GetProfiles(Arg.Any<CancellationToken>()).Returns([]);

        // ACT
        List<Profile> profiles = await _profileService.GetProfiles(default);

        // ASSERT
        profiles.Should().HaveCount(1);
        profiles.First().ID.Should().Be(1);
        profiles.First().Name.Should().Be("Standard-Profil");
    }

    [Fact]
    [Trait("Method", "GetProfiles")]
    public async Task GetProfiles_ThreeProfilesInDb_ReturnTheThree()
    {
        // ARRANGE
        DynamicProfile profile1 = TestDataHelper.CreateCompleteTestDynamicProfile();
        DynamicProfile profile2 = TestDataHelper.CreateCompleteTestDynamicProfile();
        DynamicProfile profile3 = TestDataHelper.CreateCompleteTestDynamicProfile();
        _profileRepositoryMock.GetProfiles(Arg.Any<CancellationToken>()).Returns([profile1, profile2, profile3]);

        // ACT
        List<Profile> profiles = await _profileService.GetProfiles(default);

        // ASSERT
        profiles.Should().HaveCount(3);
        profiles.Should().Contain(profile1);
        profiles.Should().Contain(profile2);
        profiles.Should().Contain(profile3);
    }

    #endregion GetProfiles

    #region SaveProfile

    [Fact]
    [Trait("Method", "SaveProfile")]
    public async Task SaveProfile_SaveSomeProfile_DbSaveTriggeredForProfile()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();

        // ACT
        await _profileService.SaveProfile(profile, default);

        // ASSERT
        await _profileRepositoryMock.ReceivedWithAnyArgs(1).SaveProfile(default, default);
        await _profileRepositoryMock.Received(1).SaveProfile(Arg.Is(profile), Arg.Any<CancellationToken>());
    }

    #endregion SaveProfile

    #region DeleteProfile

    [Fact]
    [Trait("Method", "DeleteProfile")]
    public async Task DeleteProfile_DynamicProfileWithOtherDynamicProfilesLeft_DbDeleteTriggered()
    {
        // ARRANGE
        DynamicProfile profileToDelete = TestDataHelper.CreateCompleteTestDynamicProfile(profileID: 1);
        DynamicProfile otherProfile = TestDataHelper.CreateCompleteTestDynamicProfile(profileID: 2);
        _profileRepositoryMock.GetProfiles(Arg.Any<CancellationToken>()).Returns([profileToDelete, otherProfile]);

        // ACT
        await _profileService.DeleteProfile(profileToDelete, default);

        // ASSERT
        await _profileRepositoryMock.Received(1).DeleteProfile(Arg.Is(profileToDelete), Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Method", "DeleteProfile")]
    public async Task DeleteProfile_LastDynamicProfile_ThrowsAndDoesNotDelete()
    {
        // ARRANGE
        DynamicProfile profileToDelete = TestDataHelper.CreateCompleteTestDynamicProfile(profileID: 1);
        MosqueProfile mosqueProfile = TestDataHelper.CreateCompleteTestMosqueProfile(profileID: 2);
        _profileRepositoryMock.GetProfiles(Arg.Any<CancellationToken>()).Returns([profileToDelete, mosqueProfile]);

        // ACT
        Func<Task> execution = () => _profileService.DeleteProfile(profileToDelete, default);

        // ASSERT
        await execution.Should().ThrowAsync<InvalidOperationException>();
        await _profileRepositoryMock.DidNotReceiveWithAnyArgs().DeleteProfile(default, default);
    }

    [Fact]
    [Trait("Method", "DeleteProfile")]
    public async Task DeleteProfile_LastMosqueProfile_DbDeleteTriggered()
    {
        // ARRANGE
        DynamicProfile dynamicProfile = TestDataHelper.CreateCompleteTestDynamicProfile(profileID: 1);
        MosqueProfile mosqueProfileToDelete = TestDataHelper.CreateCompleteTestMosqueProfile(profileID: 2);
        _profileRepositoryMock.GetProfiles(Arg.Any<CancellationToken>()).Returns([dynamicProfile, mosqueProfileToDelete]);

        // ACT
        await _profileService.DeleteProfile(mosqueProfileToDelete, default);

        // ASSERT
        await _profileRepositoryMock.Received(1).DeleteProfile(Arg.Is(mosqueProfileToDelete), Arg.Any<CancellationToken>());
    }

    #endregion DeleteProfile

    #region GetTimeConfig

    [Theory]
    [MemberData(nameof(ConfigurableTimeTypeValues))]
    [Trait("Method", "GetTimeConfig")]
    public void GetTimeConfig_ExistingTimeConfig_ShouldReturnConfig(ETimeType timeType)
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();

        // ACT
        GenericSettingConfiguration result = _profileService.GetTimeConfig(profile, timeType);

        // ASSERT
        result.Should().NotBeNull();
        result.TimeType.Should().Be(timeType);
    }

    [Theory]
    [MemberData(nameof(ConfigurableTimeTypeValues))]
    [Trait("Method", "GetTimeConfig")]
    public void GetTimeConfig_NonExistingTimeConfig_ShouldReturnNull(ETimeType timeType)
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();
        profile.TimeConfigs.Remove(profile.TimeConfigs.First(x => x.TimeType == timeType));

        // ACT
        GenericSettingConfiguration result = _profileService.GetTimeConfig(profile, timeType);

        // ASSERT
        result.Should().BeNull();
    }

    #endregion GetTimeConfig

    #region GetLocationConfig

    [Theory]
    [MemberData(nameof(DynamicPrayerTimeProviderValues))]
    [Trait("Method", "GetLocationConfig")]
    public void GetLocationConfig_MatchFound_ReturnValue(EDynamicPrayerTimeProviderType source)
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();

        // ACT
        BaseLocationData result = _profileService.GetLocationConfig(profile, source);

        // ASSERT
        result.Should().NotBeNull();
        result.Source.Should().Be(source);
    }

    [Theory]
    [MemberData(nameof(DynamicPrayerTimeProviderValues))]
    [Trait("Method", "GetLocationConfig")]
    public void GetLocationConfig_NoMatchFound_ReturnNull(EDynamicPrayerTimeProviderType source)
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();
        profile.LocationConfigs.Should().Contain(x => x.DynamicPrayerTimeProvider == source);
        profile.LocationConfigs.Remove(profile.LocationConfigs.First(x => x.DynamicPrayerTimeProvider == source));

        // ACT
        BaseLocationData result = _profileService.GetLocationConfig(profile, source);

        // ASSERT
        result.Should().BeNull();
    }

    #endregion GetLocationConfig

    #region UpdateLocationConfig

    [Fact]
    [Trait("Method", "UpdateLocationConfig")]
    public async Task UpdateLocationConfig_UpdateProfileLocationData_DbUpdateTriggeredForProfileLocationData()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();
        var expectedDynamicPrayerTimeProviderType = Enum.GetValues<EDynamicPrayerTimeProviderType>()
            .Where(x => x != EDynamicPrayerTimeProviderType.None)
            .ToHashSet();

        var placeInfo =
            new ProfilePlaceInfo
            {
                ExternalID = "1",
                Longitude = 1M,
                Latitude = 1M,
                InfoLanguageCode = "de",
                Country = "Deutschland",
                City = "Berlin",
                CityDistrict = "",
                PostCode = "",
                Street = "",
                TimezoneInfo = new TimezoneInfo
                {
                    DisplayName = "",
                    Name = "",
                    UtcOffsetSeconds = 0
                }
            };

        // ACT
        await _profileService.UpdateLocationConfig(profile, placeInfo, default);

        // ASSERT
        await _profileRepositoryMock.ReceivedWithAnyArgs(1).UpdateLocationConfig(default, default, default, default, default);
        await _profileRepositoryMock.Received(1).UpdateLocationConfig(
            Arg.Is(profile),
            Arg.Is(placeInfo),
            Arg.Is<List<(EDynamicPrayerTimeProviderType, BaseLocationData)>>(x => x.Select(x => x.Item1).ToHashSet().SetEquals(expectedDynamicPrayerTimeProviderType)),
            Arg.Is($"{placeInfo.City}, {profile.SequenceNo}"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    [Trait("Method", "UpdateLocationConfig")]
    public async Task UpdateLocationConfig_OneProviderFails_OthersStoredAndFailureReportedWithItsCause()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();
        ProfilePlaceInfo placeInfo = profile.PlaceInfo;

        // Semerkand needs the turkish place names, which the place service refused to give
        var placeServiceError = new ExternalServiceException("LocationIQ", EExternalServiceFailure.RateLimited, httpStatusCode: 429);
        IDynamicPrayerTimeProvider semerkandProviderMock = Substitute.For<IDynamicPrayerTimeProvider>();
        semerkandProviderMock.GetLocationInfo(Arg.Any<ProfilePlaceInfo>(), Arg.Any<CancellationToken>()).Returns<BaseLocationData>(_ => throw placeServiceError);
        _dynamicPrayerTimeProviderFactory.GetDynamicPrayerTimeProviderByDynamicPrayerTimeProvider(EDynamicPrayerTimeProviderType.Semerkand).Returns(semerkandProviderMock);

        // ACT
        List<LocationLookupResult> results = await _profileService.UpdateLocationConfig(profile, placeInfo, default);

        // ASSERT
        LocationLookupResult semerkandResult = results.Single(x => x.Provider == EDynamicPrayerTimeProviderType.Semerkand);
        semerkandResult.IsFound.Should().BeFalse();
        semerkandResult.Error.Should().BeSameAs(placeServiceError);
        results.Where(x => x.Provider != EDynamicPrayerTimeProviderType.Semerkand).Should().OnlyContain(x => x.IsFound);

        await _profileRepositoryMock.Received(1).UpdateLocationConfig(
            Arg.Is(profile),
            Arg.Is(placeInfo),
            Arg.Is<List<(EDynamicPrayerTimeProviderType, BaseLocationData)>>(x => x.Count == results.Count - 1 && x.All(y => y.Item1 != EDynamicPrayerTimeProviderType.Semerkand)),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());

        // remembered, so the missing location data can be explained and retried later
        _locationLookupStatusStore.Get(profile.ID, EDynamicPrayerTimeProviderType.Semerkand)
            .Should().BeEquivalentTo(new { ConsecutiveFailureCount = 1, IsPlaceUnknown = false, LastError = placeServiceError });
    }

    #endregion UpdateLocationConfig

    #region UpdateTimeConfig

    [Fact]
    [Trait("Method", "UpdateTimeConfig")]
    public async Task UpdateTimeConfig_UpdateProfileConfig_DbUpdateTriggeredForProfileConfig()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();
        var setting = new GenericSettingConfiguration { TimeType = ETimeType.FajrStart };

        // ACT
        await _profileService.UpdateTimeConfig(profile, ETimeType.FajrStart, setting, default);

        // ASSERT
        await _profileRepositoryMock.ReceivedWithAnyArgs(1).UpdateTimeConfig(default, default, default, default);
        await _profileRepositoryMock.Received(1).UpdateTimeConfig(Arg.Is(profile), Arg.Is(ETimeType.FajrStart), Arg.Is(setting), Arg.Any<CancellationToken>());
    }

    #endregion UpdateTimeConfig

    #region GetLocationDataDisplayText

    [Fact]
    [Trait("Method", "GetLocationDataDisplayText")]
    public void GetLocationDataDisplayText_JustBasicExecution_NoExceptions()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();

        // ACT
        Action execution = () => _profileService.GetLocationDataDisplayText(profile);

        // ASSERT
        execution.Should().NotThrow();
    }

    #endregion GetLocationDataDisplayText

    #region GetPrayerTimeConfigDisplayText

    [Fact]
    [Trait("Method", "GetPrayerTimeConfigDisplayText")]
    public void GetPrayerTimeConfigDisplayText_JustBasicExecution_NoExceptions()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();

        // ACT
        Action execution = () => _profileService.GetPrayerTimeConfigDisplayText(profile);

        // ASSERT
        execution.Should().NotThrow();
    }

    #endregion GetPrayerTimeConfigDisplayText

    #region GetActiveComplexTimeConfigs

    [Fact]
    [Trait("Method", "GetActiveComplexTimeConfigs")]
    public void GetActiveComplexTimeConfigs_ProfileWithMostlyActiveConfigs_ShouldReturnActiveConfigs()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();

        // make two of them inactive
        profile.TimeConfigs.First().CalculationConfiguration.IsTimeShown = false;
        profile.TimeConfigs.First(x => x.TimeType == ETimeType.IshaEnd).CalculationConfiguration =
            new GenericSettingConfiguration { Source = EDynamicPrayerTimeProviderType.None, TimeType = ETimeType.IshaEnd };

        // ACT
        List<GenericSettingConfiguration> activeComplexConfigs = _profileService.GetActiveComplexTimeConfigs(profile);

        // ASSERT
        activeComplexConfigs.Should().HaveCount(15);
        activeComplexConfigs.Should().AllSatisfy(config =>
        {
            config.IsTimeShown.Should().BeTrue();
            config.Source.Should().NotBe(EDynamicPrayerTimeProviderType.None);
        });
    }

    [Fact]
    [Trait("Method", "GetActiveComplexTimeConfigs")]
    public void GetActiveComplexTimeConfigs_ProfileWithNoConfigs_ShouldReturnNothing()
    {
        // ARRANGE
        DynamicProfile profile = TestDataHelper.CreateCompleteTestDynamicProfile();
        profile.TimeConfigs.Clear();

        // ACT
        List<GenericSettingConfiguration> activeComplexConfigs = _profileService.GetActiveComplexTimeConfigs(profile);

        // ASSERT
        activeComplexConfigs.Should().BeEmpty();
    }

    #endregion GetActiveComplexTimeConfigs
}