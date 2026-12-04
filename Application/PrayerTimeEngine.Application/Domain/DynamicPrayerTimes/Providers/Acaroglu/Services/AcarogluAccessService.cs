using System.Security.Cryptography;
using System.Text;
using PrayerTimeEngine.Core.Common;
using PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;

namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Services;

/// <summary>
/// Checks the password against a hash and remembers on the device that it was right.
/// </summary>
/// <remarks>
/// <para>
/// The password itself is nowhere in the code, only what PBKDF2 makes of it. That cannot be turned
/// back into the password; it can only be compared with what PBKDF2 makes of a guess, and the many
/// iterations make every guess slow. The repository is public, so the hash is public as well: how
/// well the password holds depends on how hard it is to guess.
/// </para>
/// <para>
/// To change the password, generate a new salt and hash with the same parameters (PBKDF2 with
/// HMAC-SHA256, <see cref="Iterations"/> iterations, 32 bytes) and replace the two constants. Do not
/// write the password into the repository, not into a test either.
/// </para>
/// </remarks>
public class AcarogluAccessService(IPreferenceService preferenceService) : IAcarogluAccessService
{
    internal const int Iterations = 600_000;

    private const string Salt = "8864261738F5F0EDD69004D4F1FBCB1A";
    private const string PasswordHash = "9B6D38D7A41F459E5EE422657D8E6CEA668B9E9E3FBA2FFF495646AD8CF4A06B";

    // The device stores the hash of the password that was entered, not a mere "yes": after a change
    // of the password the feature is locked again by itself.
    private const string PreferenceKey = "ACAROGLU_ACCESS";

    public bool IsUnlocked => preferenceService.GetValue(PreferenceKey, string.Empty) == PasswordHash;

    public bool TryUnlock(string password)
    {
        if (!IsRightPassword(password, Salt, PasswordHash, Iterations))
        {
            return false;
        }

        preferenceService.SetValue(PreferenceKey, PasswordHash);
        return true;
    }

    public void Lock()
    {
        preferenceService.SetValue(PreferenceKey, string.Empty);
    }

    /// <param name="password">The password that was entered; spaces around it are ignored.</param>
    /// <param name="salt">The salt as hexadecimal digits.</param>
    /// <param name="passwordHash">The expected result of PBKDF2 with HMAC-SHA256 as hexadecimal digits.</param>
    /// <param name="iterations">Number of iterations of PBKDF2.</param>
    internal static bool IsRightPassword(string? password, string salt, string passwordHash, int iterations)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        byte[] expected = Convert.FromHexString(passwordHash);
        byte[] actual = Rfc2898DeriveBytes.Pbkdf2(
            Encoding.UTF8.GetBytes(password.Trim()),
            Convert.FromHexString(salt),
            iterations,
            HashAlgorithmName.SHA256,
            expected.Length);

        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
