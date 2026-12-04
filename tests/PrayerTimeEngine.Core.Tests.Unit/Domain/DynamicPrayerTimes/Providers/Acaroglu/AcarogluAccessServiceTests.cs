using NSubstitute;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Common.Enum;
using PrayerTimeEngine.Core.Domain;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;

namespace PrayerTimeEngine.Core.Tests.Unit.Domain.DynamicPrayerTimes.Providers.Acaroglu;

/// <remarks>
/// The real password must not appear in the repository, so the check itself is tested with a
/// password and a hash of its own, and the real hash only with wrong passwords.
/// </remarks>
public class AcarogluAccessServiceTests
{
    // PBKDF2 with HMAC-SHA256, 1000 iterations and 32 bytes of "only for this test"
    private const string TestPassword = "only for this test";
    private const string TestSalt = "000102030405060708090A0B0C0D0E0F";
    private const int TestIterations = 1000;

    private readonly Dictionary<string, string> _preferences = [];
    private readonly AcarogluAccessService _service;

    public AcarogluAccessServiceTests()
    {
        IPreferenceService preferenceService = Substitute.For<IPreferenceService>();
        preferenceService.GetValue(Arg.Any<string>(), Arg.Any<string>())
            .Returns(x => _preferences.GetValueOrDefault(x.ArgAt<string>(0), x.ArgAt<string>(1)));
        preferenceService.When(x => x.SetValue(Arg.Any<string>(), Arg.Any<string>()))
            .Do(x => _preferences[x.ArgAt<string>(0)] = x.ArgAt<string>(1));

        _service = new AcarogluAccessService(preferenceService);
    }

    [Fact]
    public void IsRightPassword_RightPassword_IsAccepted()
    {
        // ARRANGE
        string hash = CreateHash(TestPassword);

        // ACT & ASSERT
        AcarogluAccessService.IsRightPassword(TestPassword, TestSalt, hash, TestIterations).Should().BeTrue();
        AcarogluAccessService.IsRightPassword($"  {TestPassword} ", TestSalt, hash, TestIterations).Should().BeTrue("spaces around the password are ignored");
    }

    [Theory]
    [InlineData("only for this tesT")]
    [InlineData("only for this test!")]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void IsRightPassword_WrongPassword_IsRejected(string? password)
    {
        // ARRANGE
        string hash = CreateHash(TestPassword);

        // ACT & ASSERT
        AcarogluAccessService.IsRightPassword(password, TestSalt, hash, TestIterations).Should().BeFalse();
    }

    [Fact]
    public void TryUnlock_WrongPassword_StaysLocked()
    {
        // ACT
        bool isRight = _service.TryUnlock("certainly not the password");

        // ASSERT
        isRight.Should().BeFalse();
        _service.IsUnlocked.Should().BeFalse();
        _preferences.Should().BeEmpty();
    }

    [Fact]
    public void IsUnlocked_NothingStored_IsLocked()
    {
        _service.IsUnlocked.Should().BeFalse();
    }

    [Fact]
    public void IsUnlocked_SomethingElseStored_IsLocked()
    {
        // ARRANGE
        // a value that a former version or a former password has left behind
        _preferences["ACAROGLU_ACCESS"] = "JA";

        // ACT & ASSERT
        _service.IsUnlocked.Should().BeFalse();
    }

    [Fact]
    public void IsAvailable_Locked_HidesTheProviderAndTheTimesOnlyItKnows()
    {
        // ARRANGE
        IAcarogluAccessService locked = Substitute.For<IAcarogluAccessService>();
        locked.IsUnlocked.Returns(false);
        IAcarogluAccessService unlocked = Substitute.For<IAcarogluAccessService>();
        unlocked.IsUnlocked.Returns(true);
        var timeTypes = new TimeTypeAttributeService();

        // no time is left that only this provider knows (docs/acaroglu/decisions.md, D-028)
        ETimeType[] onlyWithAcaroglu = [];

        // ACT & ASSERT
        locked.IsAvailable(EDynamicPrayerTimeProviderType.Acaroglu).Should().BeFalse();
        unlocked.IsAvailable(EDynamicPrayerTimeProviderType.Acaroglu).Should().BeTrue();

        foreach (EDynamicPrayerTimeProviderType provider in Enum.GetValues<EDynamicPrayerTimeProviderType>().Where(x => x != EDynamicPrayerTimeProviderType.Acaroglu))
        {
            locked.IsAvailable(provider).Should().BeTrue();
        }

        foreach (ETimeType timeType in Enum.GetValues<ETimeType>())
        {
            locked.IsAvailable(timeType, timeTypes).Should().Be(!onlyWithAcaroglu.Contains(timeType), $"{timeType} while locked");
            unlocked.IsAvailable(timeType, timeTypes).Should().BeTrue($"{timeType} while unlocked");
        }
    }

    private static string CreateHash(string password)
    {
        return Convert.ToHexString(System.Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2(
            System.Text.Encoding.UTF8.GetBytes(password),
            Convert.FromHexString(TestSalt),
            TestIterations,
            System.Security.Cryptography.HashAlgorithmName.SHA256,
            32));
    }
}
