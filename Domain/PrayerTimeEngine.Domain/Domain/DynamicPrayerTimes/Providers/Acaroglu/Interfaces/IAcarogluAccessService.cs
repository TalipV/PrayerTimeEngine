namespace PrayerTimeEngine.Core.Domain.DynamicPrayerTimes.Providers.Acaroglu.Interfaces;

/// <summary>
/// The local calculation after Acaroğlu is not offered to every user of the app: it is only shown
/// on a device on which it was unlocked with a password.
/// </summary>
/// <remarks>
/// This keeps the feature out of sight, nothing more. It does not protect the calculation: whoever
/// builds the app himself can leave the check out (docs/acaroglu/decisions.md, D-021).
/// </remarks>
public interface IAcarogluAccessService
{
    /// <summary>The feature was unlocked on this device.</summary>
    bool IsUnlocked { get; }

    /// <summary>Unlocks the feature on this device if the password is the right one.</summary>
    /// <returns>Whether the password was right.</returns>
    bool TryUnlock(string password);

    /// <summary>Hides the feature on this device again.</summary>
    void Lock();
}
